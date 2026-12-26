using System;
using System.Collections.Generic;
using System.Threading;
using IGL.Core.Config;
using IGL.Game.Speech.Signal;

namespace IGL.Game.Speech.Engine;

/// <summary>Runs the recogniser on its own thread, so the game never waits for it.</summary>
public sealed class SpeechWorker : ISpeechWorker, IDisposable
{
    // Backlog this long means the recogniser is far behind real time; capping it keeps memory flat.
    private const int MaxQueuedSamples = Levels.SampleRate * 10;

    // A recogniser that fails this often without one good result will not heal; say so to staff.
    private const int MaxRecreations = 3;

    // Long enough for an idle thread to leave, short enough that quitting never feels stuck.
    private const int DisposeJoinMs = 500;

    private enum Kind { Begin, Audio, End, Purge }

    private sealed record Message(Kind Kind, int Utterance, int Generation, short[]? Pcm = null);

    /// <summary>One thread and what it is doing. Replaced, never reused, when it gets stuck.</summary>
    private sealed class Lane
    {
        public Thread? Thread;
        public Message? Current;
        public long Serial;
    }

    private readonly Func<IRecognizer> _create;
    private readonly double _stallSeconds;

    // Guards every field below. Never held while the recogniser runs, so the main thread cannot block on it.
    private readonly object _gate = new();
    private readonly LinkedList<Message> _inbox = new();
    private readonly Queue<SpeechResult> _results = new();
    private readonly List<int> _awaiting = new(); // ended, final not yet published
    private Lane _lane = null!;
    private WorkerState _state;
    private string? _problem;
    private int? _open;
    private int _generation;
    private int _queuedSamples;
    private int _recreations;
    private int _restarts;
    private long _serial; // unique across lanes, so Watch never mistakes a new thread's message for the old one
    private long _watchedSerial;
    private double _watchedSince;
    private bool _disposed;

    /// <summary>create is slow (it loads the model) and runs on the worker thread.</summary>
    public SpeechWorker(Func<IRecognizer> create, Balance config)
    {
        _create = create;
        _stallSeconds = config.WorkerStallSeconds;
        lock (_gate) StartLane();
    }

    public WorkerState State { get { lock (_gate) return _state; } }

    public string? Problem { get { lock (_gate) return _problem; } }

    /// <summary>Stuck threads replaced so far, so the host can log each one.</summary>
    public int Restarts { get { lock (_gate) return _restarts; } }

    public void Begin(int utterance)
    {
        lock (_gate)
        {
            if (_disposed) return;
            _open = utterance;
            if (_state != WorkerState.Failed) Post(new Message(Kind.Begin, utterance, _generation));
        }
    }

    /// <summary>
    /// When the backlog is full the oldest queued audio goes first: it is the stalest speech, and Begin and
    /// End are never dropped, so every ended utterance still gets its final.
    /// </summary>
    public void Audio(short[] pcm)
    {
        lock (_gate)
        {
            if (_disposed || _state == WorkerState.Failed || _open is not int utterance)
            {
                Array.Clear(pcm);   // nobody else will
                return;
            }

            if (pcm.Length == 0 || pcm.Length > MaxQueuedSamples)
            {
                Array.Clear(pcm);
                return;
            }

            for (var node = _inbox.First; node != null && _queuedSamples + pcm.Length > MaxQueuedSamples;)
            {
                var next = node.Next;
                if (node.Value.Pcm != null) Discard(node);
                node = next;
            }
            _queuedSamples += pcm.Length;
            Post(new Message(Kind.Audio, utterance, _generation, pcm));
        }
    }

    public void End(int utterance)
    {
        lock (_gate)
        {
            if (_disposed || _open != utterance) return;
            _open = null;
            if (_state == WorkerState.Failed)
            {
                _results.Enqueue(Empty(utterance));
                return;
            }
            _awaiting.Add(utterance);
            Post(new Message(Kind.End, utterance, _generation));
        }
    }

    public void Drop()
    {
        lock (_gate)
        {
            Forget();
            // The recogniser belongs to the worker thread, so it is cleared there, ahead of the next press.
            if (!_disposed && _state != WorkerState.Failed) Post(new Message(Kind.Purge, 0, _generation));
        }
    }

    public bool TryTake(out SpeechResult result)
    {
        lock (_gate) return _results.TryDequeue(out result);
    }

    public void Watch(double now)
    {
        lock (_gate)
        {
            var stuck = _lane.Current;
            if (_disposed || _state == WorkerState.Failed || stuck == null) return;
            if (_lane.Serial != _watchedSerial)
            {
                _watchedSerial = _lane.Serial;
                _watchedSince = now;
                return;
            }
            if (now - _watchedSince <= _stallSeconds) return;

            // Its audio is gone with the stuck recogniser, so end that utterance; later ones are intact.
            if (stuck.Generation == _generation)
            {
                for (var node = _inbox.First; node != null;)
                {
                    var next = node.Next;
                    if (node.Value.Utterance == stuck.Utterance) Discard(node);
                    node = next;
                }
                var wasOpen = _open == stuck.Utterance;
                if (wasOpen) _open = null;
                if (_awaiting.Remove(stuck.Utterance) || wasOpen) _results.Enqueue(Empty(stuck.Utterance));
            }

            if (++_recreations > MaxRecreations) Fail(Strings.Get(Strings.StaffSpeechStalled));
            else
            {
                _restarts++;
                StartLane();
            }
            Monitor.PulseAll(_gate); // lets an idle abandoned thread leave
        }
    }

    public void Dispose()
    {
        Thread? thread;
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            Forget();
            thread = _lane.Thread;
            Monitor.PulseAll(_gate);
        }
        thread?.Join(DisposeJoinMs);
    }

    private static SpeechResult Empty(int utterance) => new(utterance, "", 0f, true);

    private void Forget()
    {
        _generation++;
        DiscardAll();
        _results.Clear();
        _awaiting.Clear();
        _open = null;
    }

    private void Post(Message message)
    {
        _inbox.AddLast(message);
        Monitor.PulseAll(_gate);
    }

    // Voice that will never be recognised is wiped, not left for the garbage collector.
    private void Discard(LinkedListNode<Message> node)
    {
        Wipe(node.Value);
        Remove(node);
    }

    private void DiscardAll()
    {
        foreach (var message in _inbox)
        {
            Wipe(message);
        }

        _inbox.Clear();
        _queuedSamples = 0;
    }

    private static void Wipe(Message message)
    {
        if (message.Pcm is { } pcm)
        {
            Array.Clear(pcm);
        }
    }

    private void Remove(LinkedListNode<Message> node)
    {
        _queuedSamples -= node.Value.Pcm?.Length ?? 0;
        _inbox.Remove(node);
    }

    private void Fail(string problem)
    {
        _state = WorkerState.Failed;
        _problem = problem;
        DiscardAll();
        foreach (var utterance in _awaiting) _results.Enqueue(Empty(utterance));
        _awaiting.Clear();
    }

    private void StartLane()
    {
        var lane = new Lane();
        lane.Thread = new Thread(() => Run(lane)) { IsBackground = true, Name = "Speech" };
        _lane = lane;
        _state = WorkerState.Loading;
        lane.Thread.Start();
    }

    private bool Live(Lane lane) => !_disposed && lane == _lane && _state != WorkerState.Failed;

    private Message? Take(Lane lane)
    {
        lock (_gate)
        {
            lane.Current = null;
            while (Live(lane) && _inbox.First == null) Monitor.Wait(_gate);
            if (!Live(lane)) return null;
            var message = _inbox.First!.Value;
            Remove(_inbox.First);
            lane.Current = message;
            lane.Serial = ++_serial;
            return message;
        }
    }

    private IRecognizer? Load(Lane lane)
    {
        try
        {
            var recognizer = _create();
            lock (_gate)
                if (Live(lane)) _state = WorkerState.Ready;
            return recognizer;
        }
        catch (Exception e)
        {
            var cause = e.GetBaseException();
            var what = Strings.Get(cause is DllNotFoundException ? Strings.StaffSpeechNoLibrary : Strings.StaffSpeechNoLoad);
            lock (_gate)
                if (Live(lane)) Fail(Strings.Format(Strings.StaffSpeechNotStarted, ("what", what), ("error", cause.Message)));
            return null;
        }
    }

    private void Run(Lane lane)
    {
        var recognizer = Load(lane);
        var active = (int?)null; // utterance this recogniser holds in full
        var heard = "";
        while (recognizer != null && Take(lane) is { } message)
        {
            try
            {
                switch (message.Kind)
                {
                    case Kind.Begin:
                        active = null;
                        recognizer.Reset();
                        active = message.Utterance;
                        heard = "";
                        break;
                    case Kind.Purge:
                        active = null;
                        heard = "";
                        recognizer.Purge();
                        break;
                    case Kind.Audio when active == message.Utterance:
                        recognizer.Accept(message.Pcm!);
                        var partial = recognizer.Partial();
                        if (partial == heard) break;
                        heard = partial;
                        // Vosk gives no confidence for partials; in-grammar text counts as sure.
                        Publish(lane, message, new SpeechResult(message.Utterance, partial, 1f, false));
                        break;
                    case Kind.End:
                        var final = active == message.Utterance ? recognizer.Final() : new RecognizedText("", 0f);
                        var healthy = active == message.Utterance;
                        active = null;
                        Publish(lane, message,
                            new SpeechResult(message.Utterance, final.Text, final.Confidence, true), healthy);
                        break;
                }

                Wipe(message);
            }
            catch (Exception e)
            {
                Wipe(message);
                active = null;
                if (message.Kind == Kind.End) Publish(lane, message, Empty(message.Utterance));
                Release(recognizer);
                recognizer = null;
                lock (_gate)
                {
                    lane.Current = null; // reloading the model is not a stall
                    if (!Live(lane)) break;
                    if (++_recreations > MaxRecreations)
                    {
                        Fail(Strings.Format(Strings.StaffSpeechFailing, ("error", e.GetBaseException().Message)));
                        break;
                    }
                    _state = WorkerState.Loading;
                }
                recognizer = Load(lane);
            }
        }
        Release(recognizer);
    }

    private void Publish(Lane lane, Message message, SpeechResult result, bool healthy = false)
    {
        lock (_gate)
        {
            if (!Live(lane) || message.Generation != _generation) return;
            if (result.IsFinal && !_awaiting.Remove(result.Utterance)) return;
            if (healthy) _recreations = 0;
            _results.Enqueue(result);
        }
    }

    private static void Release(IRecognizer? recognizer)
    {
        try
        {
            recognizer?.Dispose();
        }
        catch (Exception)
        {
            // Already being thrown away; a failing dispose must not take the thread, and the game, with it.
        }
    }
}
