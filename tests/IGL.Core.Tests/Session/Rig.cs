using System.Reflection;
using IGL.Core.Arena;
using IGL.Core.Config;
using IGL.Core.Infra;
using IGL.Core.Session;
using IGL.Core.Tests.Helpers;

namespace IGL.Core.Tests.Session;

/// <summary>Drives a real engine tick by tick and keeps every event.</summary>
internal sealed class Rig
{
    public const double Step = 0.05;
    private const double KeepAliveEvery = 10;

    private double _sinceActivity;

    public Rig(Balance? cfg = null, IRngFactory? rng = null, ulong seed = 7)
    {
        Cfg = cfg ?? new Balance();
        Engine = new SessionEngine(Cfg, rng ?? new SeededRngFactory(), Store, Day, seed);
    }

    public Balance Cfg { get; }
    public InMemoryStore Store { get; } = new();
    public FixedDayProvider Day { get; } = new();
    public SessionEngine Engine { get; }
    public List<GameEvent> Log { get; } = new();

    public SessionView View => Engine.Snapshot();
    public Phase Phase => View.Phase;
    public double Now => View.Now;

    /// <summary>Read through reflection so Core needs no test-only accessor.</summary>
    public SessionState State => (SessionState)typeof(SessionEngine)
        .GetField("_state", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(Engine)!;

    public IReadOnlyList<GameEvent> Tick(double dt, params InputEvent[] inputs)
    {
        IReadOnlyList<GameEvent> events = Engine.Tick(dt, inputs);
        Log.AddRange(events);
        return events;
    }

    public IReadOnlyList<GameEvent> Send(params InputEvent[] inputs) => Tick(Step, inputs);

    public IReadOnlyList<GameEvent> Press() => Send(new ButtonPressed(Now), new ButtonReleased(Now));

    public IReadOnlyList<GameEvent> Say(string text, float conf = 0.9f) => Send(new SpeechFinal(Now, Now, text, conf));

    public IReadOnlyList<GameEvent> Staff(StaffCommandId cmd) => Send(new StaffCommand(Now, cmd));

    /// <summary>Ticks until the condition holds. keepAlive releases the button now and then to beat walk-away.</summary>
    public void RunUntil(Func<bool> done, bool keepAlive = true, double maxSeconds = 200)
    {
        for (double spent = 0; !done(); spent += Step)
        {
            Assert.True(spent < maxSeconds, $"condition not reached, stuck in {Phase}");
            _sinceActivity += Step;
            if (keepAlive && _sinceActivity >= KeepAliveEvery)
            {
                _sinceActivity = 0;
                Send(new ButtonReleased(Now));
            }
            else
            {
                Send();
            }
        }
    }

    public void RunUntil(Phase phase, bool keepAlive = true) => RunUntil(() => Phase == phase, keepAlive);

    /// <summary>Takes the shortest route from Attract to the wanted phase.</summary>
    public void DriveTo(Phase phase)
    {
        if (phase == Phase.Attract)
        {
            return;
        }

        Press();
        if (phase == Phase.Calibrate)
        {
            return;
        }

        Send(new CalibrationDone(Now, -40));
        if (phase == Phase.Briefing)
        {
            return;
        }

        RunUntil(phase);   // the practice times out by itself
    }

    public RevealShown NextReveal(bool friendly = false)
    {
        int seen = Log.Count;
        RevealShown? Find() => Log.Skip(seen).OfType<RevealShown>()
            .FirstOrDefault(e => e.Reveal.Source.Friendly == friendly);
        RunUntil(() => Find() is not null);
        return Find()!;
    }

    public static string Words(ZoneId zone) => zone switch
    {
        ZoneId.A_LONG => "a long",
        ZoneId.A_SHORT => "a short",
        ZoneId.A_SITE => "a site",
        ZoneId.MID => "mid",
        ZoneId.TOWER => "tower",
        ZoneId.GARDEN => "garden",
        ZoneId.B_MAIN => "b main",
        ZoneId.B_SITE => "b site",
        _ => "vent",
    };
}
