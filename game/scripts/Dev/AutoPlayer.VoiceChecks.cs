#if DEBUG
using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using IGL.Core.Config;
using IGL.Core.Rules;
using IGL.Core.Session;
using IGL.Core.Squad;
using IGL.Core.Voice;
using IGL.Game.Bridge;
using IGL.Game.Views;
using IGL.Game.Speech.Signal;

namespace IGL.Game.Dev;

/// <summary>--auto=voice: the scripted voice checks, printing PASS or FAIL.</summary>
public sealed partial class AutoPlayer
{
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
        // The clip has not started yet: until it does, the feed still holds the last clip's times.
        var previous = _feed!.SpeechEndAt;
        // Until the new press is in, the sample is still the previous press's.
        await Until(() => latency.Last is null, 2, "the new press");
        await Until(() => _feed.SpeechEndAt != previous, 2, "the clip to start");
        var spoken = _feed.SpeechEndAt;
        var last = Wall;
        var stalled = 0.0;
        await Until(() =>
        {
            var now = Wall;
            // ponytail: any frame over 50 ms after the words end counts as a stall, the game's own hitches too;
            // compare with process CPU time if a slow game ever hides behind "not measurable".
            if (now >= spoken)
            {
                stalled += Math.Max(0, ((now - last) * 1000) - 50);
            }

            last = now;
            return latency.Last?.MoveMs is not null;
        }, 6, "the squad to move");

        var sample = latency.Last!;
        var release = (latency.ReleasedAt!.Value - spoken) * 1000;
        var move = release + sample.MoveMs!.Value;
        string After(double? ms) => ms is double v ? (release + v).ToString("F0", CultureInfo.InvariantCulture) : "-";
        _log.Line(string.Format(CultureInfo.InvariantCulture,
            "order timing, ms after the end of speech: release {0:F0}, final {1}, order {2}, move {3} ({4:F0} after release); {5:F0} stalled",
            release, After(sample.FinalMs), After(sample.OrderMs), After(sample.MoveMs), sample.MoveMs!.Value, stalled));

        var detail = string.Format(CultureInfo.InvariantCulture, "{0:F0} ms after speech, {1:F0} ms stalled", move, stalled);
        var verdict = VoiceLatency.Judge(move, stalled);
        if (verdict == MoveVerdict.NotMeasurable)
        {
            _unmeasured++;
            _log.Line("NOT MEASURABLE squad moves within 1 s of the end of speech: " + detail);
            return;
        }

        Check("squad moves within 1 s of the end of speech", verdict == MoveVerdict.Passed, detail);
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

    private string Notice => GetParent().GetChildren().OfType<MicNotice>().First().Showing;

    private async Task DeadMicrophone()
    {
        _feed!.Dead = true;
        _keys.Hold(Key.Space);
        await Seconds(2.5);
        Check("holding the button into a dead microphone says so before the switch",
            !V.KeyboardMode && Notice == Strings.Get(Strings.UiMicNoSound), Notice);
        _keys.Release(Key.Space);
        await Staff(Key.R);
        await Until(() => V.KeyboardMode, 10, "the fallback");
        await Seconds(0.3);
        Check("dead microphone switches to keyboard", V.KeyboardMode && !_voice!.Available);
        Check("the switch is announced", Notice == Strings.Get(Strings.UiMicOffDeaf), Notice);
        await Seconds(12);
        Check("stays on keyboard across a reopen", V.KeyboardMode && !_voice!.Available);
        _feed.Dead = false;
        await Seconds(3);
        Check("frames return, voice returns by itself", !V.KeyboardMode && _voice!.Working);
        Check("the return is announced", Notice == Strings.Get(Strings.UiMicBack), Notice);
    }

    private async Task Replug()
    {
        await Staff(Key.R);
        _feed!.Unplugged = true;
        await Seconds(5);
        Check("unplugged headset switches to keyboard", V.KeyboardMode && !_voice!.Working);
        Check("the unplugged headset is announced", Notice == Strings.Get(Strings.UiMicOffGone), Notice);
        _feed.Unplugged = false;
        await Seconds(3);
        Check("plugged in again, voice returns by itself", !V.KeyboardMode && _voice!.Working);
        Check("plugged in again is announced", Notice == Strings.Get(Strings.UiMicBack), Notice);
        var reveal = await Enemy();
        var scored = _scored;
        Utter(CallClip(reveal));
        await Until(() => _scored > scored, 6, "a call after replug");
        Check("voice call works after replug", _lastScored!.Record.Verdict == CallVerdict.Correct, "");
        await Staff(Key.R);
    }
}
#endif
