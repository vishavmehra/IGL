using System.Collections.Generic;
using System.Linq;
using IGL.Core.Arena;
using IGL.Core.Config;
using IGL.Core.Infra;
using IGL.Core.Leaderboard;
using IGL.Core.Voice;

namespace IGL.Core.Session;

/// <summary>The phase machine and the only way time and input enter Core.</summary>
public sealed partial class SessionEngine
{
    private readonly Balance _cfg;
    private readonly IRngFactory _rngFactory;
    private readonly ILeaderboardStore _store;
    private readonly IDayProvider _day;
    private readonly LeaderboardData _board;          // app lifetime, not session state
    private readonly ArenaGraph _arena = new();
    private SessionState _state;                      // the only mutable field: reset replaces it

    public SessionEngine(Balance cfg, IRngFactory rng, ILeaderboardStore store, IDayProvider day, ulong seed = 0)
    {
        _cfg = cfg;
        _rngFactory = rng;
        _store = store;
        _day = day;
        _board = store.Load();
        _state = new SessionState(cfg, seed, rng.Create(seed));
    }

    public IReadOnlyList<GameEvent> Tick(double dt, IReadOnlyList<InputEvent> inputs)
    {
        var events = new TickEvents();

        // Inputs handed to this tick were stamped on the old clock, so they are dropped with it.
        if (_state.ResetFrom is Phase forced)
        {
            _state.ResetFrom = null;
            ReportReset(forced, events);
            return events.All;
        }

        if (dt > 0 && double.IsFinite(dt))
        {
            _state.Now += dt;
            _state.TimeInPhase += dt;
        }

        if (_state.Phase == Phase.Reset && _state.TimeInPhase >= _cfg.ResetSeconds)
        {
            Restart();
            ReportReset(Phase.Reset, events);
            return events.All;
        }

        RunPhaseTimer(events);
        RunPractice(events);
        RunReveals(events);
        if (RunInputs(inputs, events))
        {
            return events.All;                        // staff reset: nothing else belongs to this session
        }

        RunSquad();
        RunFight(events);
        RunRoundEnd(events);
        RunSessionEnd(events);
        RunHints(events);
        return events.All;
    }

    public string GrammarJson() => Grammar.Json();

    public void ForceReset(string reason)
    {
        Phase from = _state.ResetFrom ?? _state.Phase;
        Restart();
        _state.ResetFrom = from;
    }

    private void Restart()
    {
        ulong seed = SeededRng.Mix(_state.Seed);
        _state = new SessionState(_cfg, seed, _rngFactory.Create(seed), _state.KeyboardMode);
    }

    private void ReportReset(Phase from, TickEvents events)
    {
        if (from != Phase.Attract)
        {
            events.All.Add(new PhaseChanged(_state.Now, from, Phase.Attract));
        }

        events.All.Add(new ResetCompleted(_state.Now));
    }

    private bool RunInputs(IReadOnlyList<InputEvent> inputs, TickEvents events)
    {
        // OrderBy is stable: inputs with equal stamps keep the order the Shell queued them in.
        // Most ticks carry none or one, and this runs every frame, so only two or more are sorted.
        IEnumerable<InputEvent> ordered = inputs.Count > 1 ? inputs.OrderBy(i => i.At) : inputs;
        foreach (InputEvent input in ordered)
        {
            if (input is StaffCommand { Cmd: StaffCommandId.Reset })
            {
                events.FlushSpeech();
                Phase from = _state.Phase;
                Restart();
                ReportReset(from, events);
                return true;
            }

            Handle(input, events);
        }

        events.FlushSpeech();
        return false;
    }
}
