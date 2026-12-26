using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using IGL.Core.Config;
using IGL.Game.Speech.Engine;

namespace IGL.Game.Speech.Vosk;

/// <summary>Vosk behind IRecognizer. No Godot here, so tools/speech-eval can use the same code.</summary>
public sealed class VoskEngine : IRecognizer
{
    private const float SampleRate = 16000f;

    private readonly global::Vosk.Model _model;
    private readonly string _grammar;
    private global::Vosk.VoskRecognizer _recognizer;

    // Phrases Vosk already closed at a pause: it forgets them once their result has been read.
    private readonly List<string> _closed = new();
    private float _confidence = 1f;
    private bool _disposed;
    private static int _resolverSet;

    /// <summary>
    /// Slow: loads the model. grammarJson comes from Grammar.Json(). libraryFolder is where the native
    /// Vosk library was copied, for a host that does not search there itself.
    /// </summary>
    public VoskEngine(string modelPath, string grammarJson, string? libraryFolder = null)
    {
        FindLibrary(libraryFolder);
        global::Vosk.Vosk.SetLogLevel(-1);
        _model = new global::Vosk.Model(modelPath);

        // Vosk 0.3.38 does not throw for a bad folder: it hands back a null native model, and building
        // a recogniser on it is an access violation that kills the whole process. Stop here instead.
        if (IsNull(_model))
        {
            _model.Dispose();
            throw new InvalidOperationException(
                Strings.Format(Strings.StaffModelUnreadable, ("path", modelPath)));
        }

        _grammar = grammarJson;
        try
        {
            _recognizer = CreateRecognizer();
        }
        catch
        {
            _model.Dispose();
            throw;
        }
    }

    private global::Vosk.VoskRecognizer CreateRecognizer()
    {
        var recognizer = new global::Vosk.VoskRecognizer(_model, SampleRate, _grammar);
        if (IsNull(recognizer))
        {
            recognizer.Dispose();
            throw new InvalidOperationException(Strings.Get(Strings.StaffNoRecogniser));
        }

        recognizer.SetWords(true);
        return recognizer;
    }

    // Godot loads assemblies from memory, so .NET does not look for native libraries beside them.
    private static void FindLibrary(string? folder)
    {
        if (Interlocked.Exchange(ref _resolverSet, 1) != 0) return;

        var file = OperatingSystem.IsWindows() ? "libvosk.dll"
            : OperatingSystem.IsMacOS() ? "libvosk.dylib" : "libvosk.so";
        NativeLibrary.SetDllImportResolver(typeof(global::Vosk.Model).Assembly, (name, _, _) =>
        {
            if (name != "libvosk") return IntPtr.Zero;
            foreach (var candidate in new[] { folder, AppContext.BaseDirectory })
            {
                // A full path also lets Windows find the libraries this one depends on.
                if (!string.IsNullOrEmpty(candidate)
                    && NativeLibrary.TryLoad(System.IO.Path.Combine(candidate, file), out var handle))
                {
                    return handle;
                }
            }

            return IntPtr.Zero; // the normal search, and its error if that fails too
        });
    }

    public void Reset()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _recognizer.Reset();
        Forget();
    }

    // Reset() keeps the library's audio features for the next phrase, so only a new recogniser is certain.
    public void Purge()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var fresh = CreateRecognizer();
        _recognizer.Dispose();
        _recognizer = fresh;
        Forget();
    }

    public void Accept(short[] pcm)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (pcm.Length == 0) return;

        // True means a phrase was closed at a pause.
        if (_recognizer.AcceptWaveform(pcm, pcm.Length)) Keep(_recognizer.Result());
    }

    public string Partial()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        using var json = JsonDocument.Parse(_recognizer.PartialResult());
        var open = TextOf(json.RootElement, "partial");
        var closed = string.Join(' ', _closed);
        if (open.Length == 0) return closed;
        return closed.Length == 0 ? open : $"{closed} {open}";
    }

    public RecognizedText Final()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        Keep(_recognizer.FinalResult());
        var result = new RecognizedText(string.Join(' ', _closed), _confidence);
        Forget();
        return result;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _recognizer.Dispose();
        _model.Dispose();
    }

    private void Forget()
    {
        _closed.Clear();
        _confidence = 1f;
    }

    private void Keep(string result)
    {
        using var json = JsonDocument.Parse(result);
        var text = TextOf(json.RootElement, "text");
        if (text.Length == 0) return;
        _closed.Add(text);

        // The phrase is only as sure as its weakest word; 1 stays when the library gives no words.
        if (!json.RootElement.TryGetProperty("result", out var words)) return;
        foreach (var word in words.EnumerateArray())
        {
            if (word.TryGetProperty("conf", out var conf)) _confidence = Math.Min(_confidence, conf.GetSingle());
        }
    }

    private static string TextOf(JsonElement root, string name) =>
        root.TryGetProperty(name, out var text) ? text.GetString()?.Trim() ?? "" : "";

    // The wrapper exposes no validity check, so read its private native handle. If a package update
    // renames the field, fail loudly rather than risk the native crash.
    private static bool IsNull(object wrapper)
    {
        var field = wrapper.GetType().GetField("handle", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException(Strings.Get(Strings.StaffVoskChanged));
        return ((HandleRef)field.GetValue(wrapper)!).Handle == IntPtr.Zero;
    }
}
