using System.Linq;
using IGL.Core.Config;
using IGL.Core.Session;

namespace IGL.Game.Audio;

/// <summary>
/// The attract-mode commander (flow.md 7.3). Core never asks for these lines, so the shell raises the
/// same event Core would, which gets them spoken and captioned.
/// </summary>
public sealed class AttractCommander
{
    private const double IntervalSeconds = 4;   // the docs give no schedule; roomy for 1.6 s lines

    private readonly VoiceLine[] _lines = VoiceLines.All.Where(l => l.Event == VoiceEvent.Attract).ToArray();
    private double? _due;
    private int _next;

    public VoiceLineRequested? Next(SessionView view)
    {
        if (view.Phase != Phase.Attract)
        {
            _due = null;
            return null;
        }

        // A reset restarts the logic clock, which would otherwise leave the next line far in the future.
        if (_due is not double due || view.Now < due - IntervalSeconds)
        {
            _due = view.Now + IntervalSeconds;
            return null;
        }

        if (view.Now < due || _lines.Length == 0)
        {
            return null;
        }

        _due = due + IntervalSeconds;
        var line = _lines[_next];
        _next = (_next + 1) % _lines.Length;
        return new VoiceLineRequested(view.Now, line.Id, line.Speaker);
    }
}
