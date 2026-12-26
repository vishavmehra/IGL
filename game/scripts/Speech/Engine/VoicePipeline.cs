using System;
using System.Collections.Generic;
using System.Linq;
using IGL.Core.Config;
using IGL.Core.Voice;
using IGL.Game.Speech.Signal;

namespace IGL.Game.Speech.Engine;

/// <summary>
/// Turns 16 kHz audio, the button and recogniser results into pipeline events. No Godot, no threads, no
/// clock: the caller passes wall-clock seconds, so tests can drive it.
/// </summary>
public sealed class VoicePipeline
{
    // Long enough to bridge the pauses inside a sentence, so one sentence raises one onset.
    private const double RearmQuietSeconds = 1.0;

    private sealed class Utterance
    {
        public int Number;
        public double PressAt;

        // Audio inside [StartAt, EndAt) belongs to this utterance; anything else is never kept.
        public double StartAt;
        public double EndAt = double.PositiveInfinity;
        public long Samples;
        public double? OnsetAt;
        public bool Assumed;
        public string Partial = "";

        // What the fast path already sent, so the final does not repeat it.
        public string? Early;
    }

    private readonly Balance _config;
    private readonly ISpeechWorker _worker;
    private readonly ReplayAudioBuffer _replay;
    private readonly NoiseCalibrator _calibrator;
    private readonly ClipMeter _clip;
    private readonly FastPath _fastPath;
    private readonly Vad _talkVad;
    private readonly Vad _idleVad;
    private readonly Queue<PipelineEvent> _events = new();
    private readonly Dictionary<int, Utterance> _waiting = new();

    private Utterance? _current;
    private int _number;
    private bool _held;
    private double _audioEnd = double.NegativeInfinity;

    // Button-up listening: level only. The audio is measured and dropped.
    private bool _idleArmed;
    private bool _inSpell;
    private double _quiet;
    private long _idleSamples;

    public VoicePipeline(Balance config, ISpeechWorker worker, ReplayAudioBuffer replay)
    {
        _config = config;
        _worker = worker;
        _replay = replay;
        _calibrator = new NoiseCalibrator(config);
        _clip = new ClipMeter(config.ClipFraction);
        _fastPath = new FastPath(config.FastPathStableSeconds);
        _talkVad = new Vad(config);
        _idleVad = new Vad(config);
    }

    /// <summary>Room level right now, floor, and warnings, for the meters.</summary>
    public double LevelDb { get; private set; } = -100;

    public double FloorDb => _calibrator.FloorDb;

    public bool Clipping => _clip.Clipping;

    public bool RoomTooLoud => _calibrator.TooLoud;

    public bool Calibrating => _calibrator.Running;

    /// <summary>pcm ended at now. It is not kept: the caller may reuse its buffer.</summary>
    public void PushAudio(ReadOnlySpan<short> pcm, double now)
    {
        if (pcm.Length == 0) return;
        LevelDb = Levels.Db(pcm);
        _clip.Push(pcm);
        _audioEnd = now;

        if (_calibrator.Running)
        {
            if (_calibrator.Push(pcm)) _events.Enqueue(new Calibrated(_calibrator.FloorDb));
        }
        else if (_current is { } u)
        {
            Feed(u, pcm, now);
            if (now >= u.EndAt) Finish();
        }
        else if (!_held)
        {
            // A held button without an utterance is not "talking without the button".
            Listen(pcm, now);
        }
    }

    public void SetTalking(bool talking, double now)
    {
        if (talking == _held) return;
        _held = talking;
        if (!talking)
        {
            if (_current is { } released) released.EndAt = now + _config.VoiceTailSeconds;
            return;
        }
        if (_calibrator.Running || _worker.State != WorkerState.Ready) return;

        var startAt = now;
        if (_current is { } tail)
        {
            // Audio of the tail that has not arrived yet goes to the new utterance: nothing lost or doubled.
            if (now < tail.EndAt) startAt = Math.Min(now, Math.Max(tail.StartAt, _audioEnd));
            Finish();
        }
        Begin(now, startAt);
    }

    public void StartCalibration()
    {
        if (_current is { } u)
        {
            // Its audio is room noise now; the worker still has to close it, but the answer is unwanted.
            _waiting.Remove(u.Number);
            Finish();
        }
        _idleArmed = false;
        _calibrator.Start();
    }

    /// <summary>Once per frame, after PushAudio: timers and recogniser results.</summary>
    public void Update(double now)
    {
        if (_current is { } ending && now >= ending.EndAt) Finish();

        _worker.Watch(now);
        while (_worker.TryTake(out var result))
        {
            if (!_waiting.TryGetValue(result.Utterance, out var u)) continue;
            if (result.IsFinal) Complete(u, result);
            else u.Partial = result.Text;
        }

        // Pushed every frame, not only on a new result: an unchanged partial may never be sent again.
        if (_held && _current is { } talking && _fastPath.Push(talking.Partial, now) is { } early)
        {
            talking.Early = early;
            _events.Enqueue(new PhraseHeard(talking.Number, OnsetOf(talking), early, 1f));
        }
    }

    /// <summary>Presses so far whose phrase carried an assumed onset; never reset.</summary>
    public int AssumedOnsets { get; private set; }

    public bool TryDequeue(out PipelineEvent? e) => _events.TryDequeue(out e);

    /// <summary>Reset between players: drops audio, results, events and the replay. Keeps the noise floor.</summary>
    public void Flush()
    {
        _current = null;
        _waiting.Clear();
        _events.Clear();
        _fastPath.Reset();
        _worker.Drop();
        _replay.Clear();
        _talkVad.Clear();
        _idleVad.Clear();
        _calibrator.Clear();
        _idleArmed = false;
    }

    private void Begin(double pressAt, double startAt)
    {
        var u = new Utterance { Number = ++_number, PressAt = pressAt, StartAt = startAt };
        _current = u;
        _waiting.Add(u.Number, u);
        _fastPath.Reset();
        _worker.Begin(u.Number);
        _replay.Open(u.Number);
        _talkVad.Start(FloorDb, pressAt - startAt + _config.PttIgnoreMs / 1000.0);
    }

    private void Finish()
    {
        if (_current is not { } u) return;
        _current = null;
        _worker.End(u.Number);
        _replay.Close();
        WaitForQuiet();
    }

    private void Feed(Utterance u, ReadOnlySpan<short> pcm, double now)
    {
        var chunkStart = now - (double)pcm.Length / Levels.SampleRate;
        var from = SampleAt(u.StartAt, chunkStart, pcm.Length);
        var to = SampleAt(u.EndAt, chunkStart, pcm.Length);
        if (to <= from) return;

        var part = pcm[from..to].ToArray(); // a copy: the worker keeps it
        _replay.Append(part);
        _talkVad.Push(part);
        if (_worker.State == WorkerState.Ready) _worker.Audio(part);   // nothing piles up on a dead worker
        else Array.Clear(part);
        u.Samples += part.Length;

        if (u.OnsetAt is null && _talkVad.OnsetSeconds is { } onset)
        {
            // Counted back from the newest sample, the one whose wall time is known.
            var end = chunkStart + (double)to / Levels.SampleRate;
            var at = Math.Max(u.PressAt, end - ((double)u.Samples / Levels.SampleRate - onset));
            u.OnsetAt = at;
            _events.Enqueue(new OnsetHeard(at));
        }
    }

    private static int SampleAt(double time, double chunkStart, int length) =>
        (int)Math.Clamp(Math.Round((time - chunkStart) * Levels.SampleRate), 0, length);

    private void Listen(ReadOnlySpan<short> pcm, double now)
    {
        if (!_idleArmed) Arm();

        // Cut into frames so that the answer does not depend on the size of the captured chunks.
        var frame = Levels.SampleRate * _config.VadFrameMs / 1000;
        for (var from = 0; from < pcm.Length; from += frame)
        {
            var part = pcm.Slice(from, Math.Min(frame, pcm.Length - from));
            if (_inSpell)
            {
                var margin = FloorDb > _config.CalibrationLoudFloorDb ? _config.VadLoudMarginDb : _config.VadMarginDb;
                _quiet = Levels.Db(part) > FloorDb + margin ? 0 : _quiet + (double)part.Length / Levels.SampleRate;
                if (_quiet >= RearmQuietSeconds) Arm();
                continue;
            }
            _idleVad.Push(part);
            _idleSamples += part.Length;
            if (_idleVad.OnsetSeconds is not { } onset) continue;

            var end = now - (double)(pcm.Length - from - part.Length) / Levels.SampleRate;
            _events.Enqueue(new OnsetHeard(end - ((double)_idleSamples / Levels.SampleRate - onset)));
            WaitForQuiet();
        }
    }

    private void Arm()
    {
        _idleArmed = true;
        _inSpell = false;
        _idleSamples = 0;
        _idleVad.Start(FloorDb, 0);
    }

    private void WaitForQuiet()
    {
        _idleArmed = true;
        _inSpell = true;
        _quiet = 0;
    }

    private double OnsetOf(Utterance u)
    {
        if (u.OnsetAt is { } heard) return heard;
        if (!u.Assumed) AssumedOnsets++;   // once per press, though it may send two phrases
        u.Assumed = true;
        return u.PressAt + _config.NoOnsetSeconds;
    }

    private void Complete(Utterance u, SpeechResult result)
    {
        // A replaced, stuck worker answers for an utterance that is still open.
        if (ReferenceEquals(u, _current))
        {
            _current = null;
            _replay.Close();
            WaitForQuiet();
        }
        _waiting.Remove(u.Number);

        var text = result.Text.Trim();
        if (u.Early is { } early)
        {
            text = NewPart(early, text);
            if (text.Length == 0) return;
        }
        else if (text.Length == 0 && u.OnsetAt is null)
        {
            return; // a silent tap of the button
        }
        _events.Enqueue(new PhraseHeard(u.Number, OnsetOf(u), text, result.Confidence));
    }

    /// <summary>
    /// What the final adds to the order already sent. If it starts with that order, only the words after it
    /// are passed on; if the recogniser changed its mind, the whole final is. Either way nothing is passed
    /// on unless it holds a zone or a different order, so noise after an order never asks for a repeat.
    /// </summary>
    private string NewPart(string early, string final)
    {
        var sent = Synonyms.Tokenise(early);
        var words = Synonyms.Tokenise(final);
        var startsWithSent = words.Take(sent.Count).SequenceEqual(sent);
        var rest = startsWithSent ? string.Join(' ', words.Skip(sent.Count)) : final;
        // The tokeniser dropped [unk]; the parser needs it to refuse a lone site letter.
        if (startsWithSent && rest.Length > 0 && final.Contains(Grammar.Unknown, StringComparison.Ordinal))
            rest += " " + Grammar.Unknown;

        // Confidence 1 only asks "is there anything here"; Core still judges the real confidence.
        var parsed = CallParser.Parse(rest, 1f, _config);
        var adds = parsed.Zone is not null
            || (parsed.Order is { } order && order != CallParser.Parse(early, 1f, _config).Order);
        return adds ? rest : "";
    }
}
