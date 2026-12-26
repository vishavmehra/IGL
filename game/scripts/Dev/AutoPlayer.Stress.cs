#if DEBUG
using System.Globalization;
using System.Linq;
using Godot;
using IGL.Core.Config;
using IGL.Core.Session;
using IGL.Game.Bridge;

namespace IGL.Game.Dev;

/// <summary>
/// --auto=stress, performance.md 3.2: whole sessions with no rest in attract, the button held 3 s at a
/// time through every round, a voice line asked for every 0.5 s and the board window open. Reveals are
/// Core's, so they never overlap. Frame times of round 3 are reported apart. With --wav=folder the calls
/// are recorded clips through the real recogniser, so the latencies mean something.
/// </summary>
public sealed partial class AutoPlayer
{
    private const double HoldSeconds = 3;
    private const double RestSeconds = 0.25;
    private const double LineSeconds = 0.5;

    private readonly FrameStats _round3 = new();
    private double _releaseAt = double.PositiveInfinity;
    private double _holdAt;
    private double _lineAt;
    private int _line;
    private int _holds;
    private int _fakes;
    private ulong _frameAt;

    private bool Stressing => _options.Auto == "stress";

    private void Stress(SessionView view)
    {
        var inRound = view.Phase is Phase.RoundIntro or Phase.RoundLive or Phase.RoundResolve;
        if (_clock >= _releaseAt || (!inRound && !double.IsPositiveInfinity(_releaseAt)))
        {
            _keys.Release(Key.Space);
            _releaseAt = double.PositiveInfinity;
            _holdAt = _clock + RestSeconds;
        }

        if (!inRound)
        {
            return;
        }

        if (double.IsPositiveInfinity(_releaseAt) && _clock >= _holdAt)
        {
            _keys.Hold(Key.Space);
            _releaseAt = _clock + HoldSeconds;
            _holds++;
            if (_toSay.Count > 0 && ClipMeaning(_toSay.Dequeue()) is { } clip)
            {
                After(PressToSpeak, () => Play(clip));
            }
        }

        if (_clock >= _lineAt)
        {
            _lineAt = _clock + LineSeconds;
            var line = VoiceLines.All[_line++ % VoiceLines.All.Count];
            ((CoreHost)_host).Dispatch(new VoiceLineRequested(view.Now, line.Id, line.Speaker));
        }
    }

    // Wall time between frames: Godot caps delta, which would hide a long hitch.
    public override void _Process(double delta)
    {
        var now = Time.GetTicksUsec();
        if (Stressing && !_finished && _frameAt != 0 && _view is
            { RoundIndex: 2, Phase: Phase.RoundIntro or Phase.RoundLive or Phase.RoundResolve })
        {
            _round3.Add((now - _frameAt) / 1000.0);
        }

        _frameAt = now;
    }

    private void StressReport()
    {
        var latency = ((CoreHost)_host).Latency;
        var board = GetParent().GetChildren().OfType<Board.LeaderboardWindow>().FirstOrDefault();
        _log.Line(string.Format(CultureInfo.InvariantCulture,
            "STRESS round 3: {0} frames, median {1:F1} ms, p99 {2:F1} ms, longest {3:F1} ms; button held {4} times; "
            + "{5} lines asked for; {6} fake reveals; board window {7}",
            _round3.Count, _round3.Percentile(0.5), _round3.Percentile(0.99), _round3.Worst, _holds, _line, _fakes,
            board?.Visible == true ? "open" : "CLOSED"));
        _log.Line(string.Format(CultureInfo.InvariantCulture,
            "STRESS voice: release to final n {0} p95 {1:F0} ms; to squad moving n {2} p95 {3:F0} ms{4}",
            latency.Count(s => s.FinalMs), latency.Percentile(s => s.FinalMs, 0.95) ?? 0,
            latency.Count(s => s.MoveMs), latency.Percentile(s => s.MoveMs, 0.95) ?? 0,
            _feed is null ? " (words injected: no --wav, so not a measurement)" : ""));
    }
}
#endif
