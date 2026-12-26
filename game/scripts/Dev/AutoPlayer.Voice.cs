#if DEBUG
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Godot;
using IGL.Core.Arena;
using IGL.Core.Rules;
using IGL.Core.Session;
using IGL.Core.Voice;
using IGL.Game.Bridge;
using IGL.Game.Speech;
using IGL.Game.Speech.Signal;

namespace IGL.Game.Dev;

/// <summary>
/// Voice with the WAV feed: holds the button, says a clip, measures what comes back.
/// </summary>
public sealed partial class AutoPlayer
{
    private const double PressToSpeak = 0.15;   // a person starts a moment after pressing
    private const double SpeakToRelease = 0.15;

    private readonly Queue<string> _toSay = new();
    private readonly List<WavClip> _said = new();
    private readonly List<double> _onsets = new();   // wall time at which each clip's speech started
    // The check's own record of the logic clock, so that it does not trust the game's mapping.
    private readonly List<(double Wall, double Logic)> _ticks = new();
    private readonly List<double> _onsetErrors = new();
    private readonly List<double> _orderDelays = new();
    private VoiceSpeechSource? _voice;
    private WavFeed? _feed;
    private double _talkUntil;
    private double _calibrateAt;
    private int _heard;
    private int _unmeasured;
    private int _unrecognised;
    private int _scored;
    private int _orders;
    private CallScored? _lastScored;
    private double _orderAtWall;
    private bool _orderWhileHeld;
    private bool _replayChecked;

    public void UseVoice(VoiceSpeechSource? voice, WavFeed? feed)
    {
        _voice = voice;
        _feed = feed;
    }

    private static double Wall => Time.GetTicksUsec() / 1e6;

    // Same meaning, not same words: any clip that parses to what the player wants to say.
    private WavClip? ClipMeaning(string text)
    {
        var want = CallParser.Parse(text, 1f, _host.Config);
        var same = _feed!.Clips.Where(c => c.Parsed.Unrecognised == want.Unrecognised
            && c.Parsed.Zone == want.Zone && c.Parsed.Order == want.Order
            && (c.Parsed.Count ?? 1) == (want.Count ?? 1)).ToList();
        return same.Count == 0 ? null : same[_log.Sessions % same.Count];
    }

    private void SpeakNext(SessionView view)
    {
        if (_feed is null || _toSay.Count == 0 || _clock < _talkUntil || view.Phase is not (Phase.RoundLive or Phase.Briefing))
        {
            return;
        }

        var text = _toSay.Dequeue();
        if (ClipMeaning(text) is not { } clip)
        {
            _log.Line("no clip says: " + text);
            return;
        }

        Utter(clip);
    }

    /// <summary>Button down, the clip, button up.</summary>
    private void Utter(WavClip clip, bool release = true)
    {
        var speech = (double)clip.End / 16000;
        _keys.Hold(Key.Space);
        After(PressToSpeak, () => Play(clip));
        if (release)
        {
            After(PressToSpeak + speech + SpeakToRelease, () => _keys.Release(Key.Space));
        }

        _talkUntil = _clock + PressToSpeak + speech + 0.6;
    }

    private void Play(WavClip clip)
    {
        _feed!.Play(clip);
        _said.Add(clip);
        _onsets.Add(_feed.SpeechStartAt);
    }

    // What was on screen then: the last tick before it, at most one tick on. A stalled screen stands still.
    private double LogicAt(double wall)
    {
        var tick = _ticks.LastOrDefault(t => t.Wall <= wall);
        return tick.Logic + Math.Min(wall - tick.Wall, Step);
    }

    private void HearVoice(GameEvent e)
    {
        switch (e)
        {
            case UtteranceHeard heard:
                _heard++;
                if (heard.Utterance.Unrecognised)
                {
                    _unrecognised++;
                }

                if (_feed is not null)
                {
                    _log.Line($"heard '{heard.Utterance.RawText}' conf {heard.Utterance.Confidence:F2}"
                        + $" (said '{(_said.Count > 0 ? _said[^1].Phrase : "-")}')");
                }

                break;
            case CallScored scored:
                _scored++;
                _lastScored = scored;
                if (_feed is not null && _onsets.Count > 0)
                {
                    var said = _onsets.Select(LogicAt).MinBy(o => Math.Abs(o - scored.Record.OnsetAt));
                    var error = scored.Record.OnsetAt - said;
                    _onsetErrors.Add(error);
                    _log.Line($"call {scored.Record.Verdict} reaction {scored.Record.ReactionSec:F2} s, onset off by {error * 1000:F0} ms");
                }

                break;
            case OrderAccepted order:
                _orders++;
                _orderAtWall = Wall;
                _orderWhileHeld = Input_.Held;
                if (_feed is not null)
                {
                    var delay = _orderAtWall - _feed.SpeechEndAt;
                    _orderDelays.Add(delay);
                    _log.Line($"order {order.Order} {delay * 1000:F0} ms after the speech ended, button {(_orderWhileHeld ? "held" : "up")}");
                }

                break;
            case PhaseChanged { To: Phase.Calibrate } started:
                _calibrateAt = started.At;
                break;
            case PhaseChanged { From: Phase.Calibrate, To: Phase.Briefing } done when _voice is not null:
                var took = done.At - _calibrateAt;
                _log.Line($"calibration took {took:F2} s (timeout {_host.Config.CalibrateTimeoutSeconds}), floor {_voice.FloorDb:F1} dB");
                break;
            case PhaseChanged { To: Phase.Replay }:
                _replayChecked = false;
                break;
            case PhaseChanged { From: Phase.Replay } when _feed is not null:
                if (!_replayChecked)
                {
                    _log.Line("replay: not checked");
                }

                break;
            case VoiceLineRequested line when _feed is not null && line.LineId.Contains("AGAIN"):
                _log.Line("line " + line.LineId);
                break;
            case ResetCompleted when _voice is not null:
                VoiceReport();
                break;
        }
    }

    // Asked during the replay screen, as ReplayView does.
    private void CheckReplay(SessionView view)
    {
        if (_feed is null || _replayChecked || view.Phase != Phase.Replay || view.Result?.BestCall is not { } best)
        {
            return;
        }

        _replayChecked = true;
        if (_voice?.Replay?.ClipFor(best.OnsetAt) is not AudioStreamWav stream)
        {
            _log.Line("replay: NO CLIP");
            return;
        }

        var replay = MemoryMarshal.Cast<byte, short>(stream.Data).ToArray();
        var ranked = _said.Distinct().Select(c => (Clip: c, Match: Likeness(replay, c.Pcm)))
            .OrderByDescending(x => x.Match).ToList();
        var top = ranked[0];
        var right = top.Clip.Parsed.Zone == best.Said && top.Match > 0.9;
        _log.Line(string.Format(CultureInfo.InvariantCulture,
            "replay: {0} {1:F2} s, best call {2}, closest fed clip '{3}' correlation {4:F3}, next {5:F3}",
            right ? "RIGHT WORDS" : "WRONG WORDS", replay.Length / 16000.0, best.Said, top.Clip.Phrase, top.Match,
            ranked.Count > 1 ? ranked[1].Match : 0));
    }

    // Best normalised correlation over all shifts: coarse on 10 ms loudness, then exact around it.
    private static double Likeness(short[] replay, short[] fed)
    {
        const int Step = 160;
        static double[] Loudness(short[] x) =>
            x.Chunk(Step).Select(c => c.Average(s => Math.Abs((double)s))).ToArray();

        var a = Loudness(replay);
        var b = Loudness(fed);
        var coarse = Enumerable.Range(-a.Length + 1, a.Length + b.Length - 1)
            .MaxBy(shift => Enumerable.Range(0, a.Length)
                .Sum(i => i + shift >= 0 && i + shift < b.Length ? a[i] * b[i + shift] : 0));
        var best = 0.0;
        for (var lag = (coarse * Step) - (2 * Step); lag <= (coarse * Step) + (2 * Step); lag++)
        {
            double ab = 0, aa = 0, bb = 0;
            for (var i = 0; i < replay.Length; i++)
            {
                double y = i + lag >= 0 && i + lag < fed.Length ? fed[i + lag] : 0;
                ab += replay[i] * y;
                aa += (double)replay[i] * replay[i];
                bb += y * y;
            }

            best = Math.Max(best, ab / Math.Sqrt((aa * bb) + 1));
        }

        return best;
    }

    private void VoiceReport()
    {
        static string Range(List<double> x) => x.Count == 0 ? "none"
            : $"{x.Count}: median {x.Order().ElementAt(x.Count / 2) * 1000:F0} ms, {x.Min() * 1000:F0} to {x.Max() * 1000:F0}";

        _log.Line($"voice: samples left {_voice!.BufferedSamples}, last heard '{_voice.LastHeard}', "
            + $"worst voice frame {_voice.WorstFrameMs:F1} ms, working {_voice.Working}, keyboard {_view?.KeyboardMode}");
        if (_feed is null)
        {
            return;
        }

        var latency = ((CoreHost)_host).Latency;
        foreach (var (name, pick) in new (string, Func<VoiceLatencySample, double?>)[]
            { ("final", s => s.FinalMs), ("order", s => s.OrderMs), ("move", s => s.MoveMs), ("reply", s => s.ReplyMs) })
        {
            _log.Line(string.Format(CultureInfo.InvariantCulture, "latency release to {0}: n {1}, p50 {2:F0} ms, p95 {3:F0} ms",
                name, latency.Count(pick), latency.Percentile(pick, 0.5), latency.Percentile(pick, 0.95)));
        }

        _log.Line($"voice: onset error {Range(_onsetErrors)}; order after speech {Range(_orderDelays)}");
        _log.Line(string.Format(CultureInfo.InvariantCulture, "voice: process {0:F0} MB",
            System.Diagnostics.Process.GetCurrentProcess().WorkingSet64 / 1048576.0));
        _voice.WorstFrameMs = 0;
        _said.Clear();
        _onsets.Clear();
        _ticks.Clear();   // the logic clock restarts
        _toSay.Clear();
    }
}
#endif
