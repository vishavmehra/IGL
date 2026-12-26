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
/// --auto=voice runs the scripted voice checks and prints PASS or FAIL.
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
        if (_feed is null || _toSay.Count == 0 || _clock < _talkUntil || view.Phase != Phase.RoundLive)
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
        if (_host.ReplayAudio?.ClipFor(best.OnsetAt) is not AudioStreamWav stream)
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
            { ("final", s => s.FinalMs), ("order", s => s.OrderMs), ("move", s => s.MoveMs) })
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

    private async Task RunVoiceChecks()
    {
        try
        {
            await LoadingStaysUsable();
            await Calibrates();
            await CallAndOrder();
            await SilentAndNonsense();
            await FastPathMovesSquad();
            await ResetForgetsVoice();
            await Replug();
            await DeadMicrophone();
        }
        catch (Exception e)
        {
            _failed++;
            _log.Line("FAIL check script: " + e.Message);
        }

        _log.Line($"CHECKS passed={_passed} failed={_failed} not_measurable={_unmeasured}");
        Finish();
    }

    private async Task LoadingStaysUsable()
    {
        var start = Wall;
        var last = Wall;
        var worst = 0.0;
        await Seconds(0.2);
        if (!_voice!.Working)
        {
            await Staff(Key.M);
            Check("staff screen opens while the model loads", Overlay.StaffOpen);
            await Staff(Key.M);
        }

        await Until(() =>
        {
            worst = Math.Max(worst, Wall - last);
            last = Wall;
            // Unavailable with no problem is only slowness: the game is on the keyboard until it is ready.
            if (!_voice.Available && _voice.Problem is not null)
            {
                throw new InvalidOperationException(_voice.Problem);
            }

            return _voice.Working && _view?.KeyboardMode != true;
        }, 200, "the speech model");
        _log.Line($"model ready {Wall - start:F1} s into the checks; longest gap between ticks {worst * 1000:F0} ms");
    }

    private async Task Calibrates()
    {
        await DriveTo(Phase.Calibrate);
        var from = V.Now;
        await Until(() => V.Phase != Phase.Calibrate, 5, "end of calibration");
        var took = V.Now - from;
        Check("calibration ends before the timeout",
            took < _host.Config.CalibrateTimeoutSeconds - 0.1 && _voice!.FloorDb < -60, $"{took:F2} s, floor {_voice!.FloorDb:F1}");
    }

    // Waits for a real enemy that has not been called yet.
    private async Task<RevealView> Enemy()
    {
        for (var attempt = 0; attempt < 3; attempt++)
        {
            await DriveTo(Phase.RoundLive);
            await Until(() => V.Phase != Phase.RoundLive || V.Reveals.Any(r => !r.Friendly), 20, "a reveal");
            if (V.Reveals.FirstOrDefault(r => !r.Friendly) is { } reveal)
            {
                return reveal;
            }
        }

        throw new TimeoutException("no enemy shown");
    }

    private WavClip CallClip(RevealView r) => ClipMeaning(
        (Math.Min(r.Count, 3) switch { 2 => "two ", 3 => "three ", _ => "one " })
        + Synonyms.ZonePhrases.First(p => p.Zone == r.Zone).Phrase)!;

    private async Task CallAndOrder()
    {
        var reveal = await Enemy();
        var scored = _scored;
        var clip = CallClip(reveal);
        Utter(clip);
        // A frame that hangs in mid-sentence: the logic clock loses the time, and the onset must not move.
        After(PressToSpeak + (clip.Start / 16000.0) + 0.2, () => System.Threading.Thread.Sleep(500));
        await Until(() => _scored > scored, 6, "a scored call");
        var record = _lastScored!.Record;
        Check("spoken call scores Correct", record.Verdict == CallVerdict.Correct, $"{record.Verdict} at {reveal.Zone}");
        Check("reaction counted from speech start", Math.Abs(_onsetErrors[^1]) < 0.1, $"off by {_onsetErrors[^1] * 1000:F0} ms");
        await Seconds(1);

        await LiveWithTimeToSpeak();
        var orders = _orders;
        Utter(ClipMeaning("rotate a")!);
        await MovesInTime();
        await Until(() => _orders > orders, 6, "an order");
        Check("spoken order moves the squad", V.Bots.All(b => b.Order == OrderId.ROTATE_A), "");
        await Seconds(1.5);
    }

    // Speech begun just before the hit can end in the next round's intro, where the engine ignores it.
    private async Task LiveWithTimeToSpeak()
    {
        await DriveTo(Phase.RoundLive);
        if (V.HitIn is not > 5)
        {
            await DriveTo(Phase.RoundIntro);
            await DriveTo(Phase.RoundLive);
        }
    }

    // AT-04, on the press just made.
    private async Task MovesInTime()
    {
        var latency = ((CoreHost)_host).Latency;
        // Until the new press is in, the sample is still the previous press's.
        await Until(() => latency.Last is null, 2, "the new press");
        var last = Wall;
        var stalled = 0.0;
        await Until(() =>
        {
            var now = Wall;
            // ponytail: any frame over 50 ms after the release counts as a stall, the game's own hitches too;
            // compare with process CPU time if a slow game ever hides behind "not measurable".
            if (latency.Last is not null)
            {
                stalled += Math.Max(0, ((now - last) * 1000) - 50);
            }

            last = now;
            return latency.Last?.MoveMs is not null;
        }, 6, "the squad to move");

        var move = latency.Last!.MoveMs!.Value;
        var detail = string.Format(CultureInfo.InvariantCulture, "{0:F0} ms after release, {1:F0} ms stalled", move, stalled);
        var verdict = VoiceLatency.Judge(move, stalled);
        if (verdict == MoveVerdict.NotMeasurable)
        {
            _unmeasured++;
            _log.Line("NOT MEASURABLE squad moves within 1 s of release: " + detail);
            return;
        }

        Check("squad moves within 1 s of release", verdict == MoveVerdict.Passed, detail);
        _log.Line("release to movement: " + detail);
    }

    private async Task SilentAndNonsense()
    {
        await Staff(Key.R);
        await DriveTo(Phase.RoundLive);
        var heard = _heard;
        _keys.Tap(Key.Space, ticks: 10);
        await Seconds(2);
        Check("silent tap gives nothing", _heard == heard && _voice!.LastHeard.Length == 0, $"'{_voice!.LastHeard}'");

        var nonsense = _feed!.Clips.Where(c => c.Nonsense && c.Parsed.Unrecognised).ToList();
        Check("the clip set has nonsense to try", nonsense.Count >= 3, $"{nonsense.Count} clips");
        foreach (var clip in nonsense)
        {
            await LiveWithTimeToSpeak();
            var unrecognised = _unrecognised;
            var scored = _scored;
            var orders = _orders;
            Utter(clip);
            await Until(() => _unrecognised > unrecognised || _scored > scored || _orders > orders, 6, "an answer to nonsense");
            Check($"nonsense {clip.File} is asked again", _unrecognised > unrecognised && _scored == scored && _orders == orders);
            await Seconds(1);
        }
    }

    private async Task FastPathMovesSquad()
    {
        await Staff(Key.R);
        await DriveTo(Phase.RoundLive);
        var orders = _orders;
        var unrecognised = _unrecognised;
        var clip = ClipMeaning("rotate b")!;
        Utter(clip, release: false);
        await Seconds(PressToSpeak + (clip.End / 16000.0) + 1.5);
        Check("fast path moves the squad before release", _orders == orders + 1 && _orderWhileHeld && Input_.Held,
            $"orders {_orders - orders}");
        _keys.Release(Key.Space);
        await Seconds(1.5);
        Check("release adds no second order and no say-again", _orders == orders + 1 && _unrecognised == unrecognised);
    }

    private async Task ResetForgetsVoice()
    {
        // Mid-sentence, then with the answer still in the recogniser.
        foreach (var afterRelease in new[] { false, true })
        {
            await Staff(Key.R);
            var reveal = await Enemy();
            var clip = CallClip(reveal);
            Utter(clip, release: false);
            await Seconds(PressToSpeak + (clip.End / 16000.0 * (afterRelease ? 1 : 0.6)));
            var held = _voice!.BufferedSamples;
            if (afterRelease)
            {
                _keys.Release(Key.Space);
                await Seconds(0.05);
            }

            var heard = _heard;
            _keys.Tap(Key.R, shift: true, ctrl: true);
            await Seconds(0.1);
            _keys.Release(Key.Space);
            await Seconds(3);
            var when = afterRelease ? "after release" : "mid-sentence";
            Check($"reset {when} empties the voice buffer", held > 0 && _voice.BufferedSamples == 0, $"{held} -> {_voice.BufferedSamples}");
            Check($"reset {when}: no old result arrives", _heard == heard && _voice.LastHeard.Length == 0, $"'{_voice.LastHeard}'");
        }
    }

    private async Task DeadMicrophone()
    {
        _feed!.Dead = true;
        await Seconds(8);
        Check("dead microphone switches to keyboard", V.KeyboardMode && !_voice!.Available);
        await Seconds(12);
        Check("stays on keyboard across a reopen", V.KeyboardMode && !_voice!.Available);
        _feed.Dead = false;
        await Seconds(3);
        Check("frames return, voice returns by itself", !V.KeyboardMode && _voice!.Working);
    }

    private async Task Replug()
    {
        await Staff(Key.R);
        _feed!.Unplugged = true;
        await Seconds(5);
        Check("unplugged headset switches to keyboard", V.KeyboardMode && !_voice!.Working);
        _feed.Unplugged = false;
        await Seconds(3);
        Check("plugged in again, voice returns by itself", !V.KeyboardMode && _voice!.Working);
        var reveal = await Enemy();
        var scored = _scored;
        Utter(CallClip(reveal));
        await Until(() => _scored > scored, 6, "a call after replug");
        Check("voice call works after replug", _lastScored!.Record.Verdict == CallVerdict.Correct, "");
        await Staff(Key.R);
    }
}
#endif
