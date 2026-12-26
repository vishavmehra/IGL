using Godot;
using IGL.Core.Config;
using IGL.Core.Rules;
using IGL.Core.Session;
using IGL.Core.Squad;
using IGL.Core.Voice;
using IGL.Game.Audio;
using IGL.Game.Boot;
using IGL.Game.Bridge;

namespace IGL.Game.Views;

/// <summary>Match HUD state. It repeats what Core reports and only formats it; drawing is in HudView.Draw and HudView.Voice.</summary>
public partial class HudView : Node2D, IGameView
{
    private const float HeardSeconds = 3f;
    private const float OrderSeconds = 2.2f;
    private const float PopupSeconds = 1.4f;
    private const float CaptionSeconds = 1.8f; // content.md 8
    private const float LastCallSeconds = 1.8f;

    private enum Mark { None, Good, Close, Bad }

    private IGameHost? _host;

    private string _round = "";
    private string _score = "0";
    private string _hitIn = "";
    private string _heard = "";
    private string _order = "";
    private string _popup = "";
    private string _popupReason = "";
    private string? _bonusId;   // why the order accepted on this tick could earn points
    private int _callPoints;
    private int _orderPoints;
    private string _captionNew = "";
    private string _captionOld = "";
    private string _hintFirst = "";
    private string _hintSecond = "";
    private string? _hintFirstId;
    private string? _hintSecondId;
    private string _roundResult = "";
    private string _roundScore = "";
    private readonly string[] _botNames = new string[4];
    private readonly string[] _botOrders = new string[4];
    private readonly OrderId?[] _botOrderIds = new OrderId?[4];

    private Mark _mark;
    private bool _orderOnTime;
    private bool _popupGain;
    private bool _scoredThisTick;
    private bool _foughtThisTick;
    private bool _unrecognised;
    private bool _resolving;
    private bool _roundWon;
    private bool _keyboard;
    private bool _talking;
    private int _roundIndex = -1;
    private int _total;
    private int _tenths = -1;
    private float _heardLeft;
    private float _orderLeft;
    private float _popupLeft;
    private float _captionNewLeft;
    private float _captionOldLeft;

    // Animation only; no rule reads any of these.
    private const int WaveBars = 56;
    private const float WaveStep = 1f / 30f;

    private readonly float[] _wave = new float[WaveBars];
    private readonly double[] _botChangedAt = new double[4];
    private BotId? _orderBot;
    private double _time;
    private double _heardAt;
    private double _orderAt;
    private double _talkAt = -10;
    private double _roundAt;
    private double _resolveAt;
    private double _lastCallAt = -LastCallSeconds;
    private float _waveClock;
    private float _scoreShown;
    private bool _intro;

    /// <summary>Speech level 0..1 for the voice strip, set by the meter; 0 without a microphone.</summary>
    /// <summary>The frames are a recording: only the words, the captions and the table remain.</summary>
    public bool Replaying { get; set; }

    /// <summary>The player's recording is coming out of the speakers, so the replay shows who is talking.</summary>
    public bool VoicePlaying
    {
        get => _voicePlaying;
        set
        {
            if (_voicePlaying != value)
            {
                _voicePlaying = value;
                QueueRedraw();
            }
        }
    }

    private bool _voicePlaying;

    internal static float MicLevel { get; set; }

    public override void _EnterTree() => VoiceLinePlayer.Started += OnLine;

    public override void _ExitTree() => VoiceLinePlayer.Started -= OnLine;

    // Only lines that really start are captioned; a dropped one never shows.
    private void OnLine(string lineId)
    {
        if (Caption.IsTeammate(lineId))
        {
            _captionOld = _captionNew;
            _captionOldLeft = _captionNewLeft;
            _captionNew = lineId;
            _captionNewLeft = CaptionSeconds;
            QueueRedraw();
        }
    }

    public void Bind(IGameHost host)
    {
        _host = host;
        for (var i = 0; i < _botNames.Length; i++)
        {
            _botNames[i] = ((BotId)i).ToString().ToUpperInvariant();
            _botOrders[i] = "";
        }

        QueueRedraw();
    }

    public void OnEvent(GameEvent e)
    {
        switch (e)
        {
            case UtteranceHeard heard:
                var u = heard.Utterance;
                _heard = u.Unrecognised ? Strings.Get(Strings.UiSayAgain) : HeardText(u);
                _mark = Mark.None;
                _unrecognised = u.Unrecognised;
                _heardLeft = HeardSeconds;
                _heardAt = _time;
                break;
            case LastCallShown:
                _lastCallAt = _time;
                break;
            case CallScored scored:
                Scored(scored.Record);
                _scoredThisTick = true;
                break;
            case FightResolved:
                _foughtThisTick = true;
                break;
            case OrderAccepted accepted:
                // Only these two orders carry a bonus; whether it was paid is read from the score.
                _bonusId = accepted.Order switch
                {
                    OrderId.HOLD => Strings.UiPopupReadFake,
                    OrderId.PUSH_MID => Strings.UiPopupPushMid,
                    _ => _bonusId,
                };
                _order = OrderText(accepted.Order) + "  ·  " + accepted.BotCallSign.ToUpperInvariant();
                _orderBot = System.Enum.TryParse<BotId>(accepted.BotCallSign, true, out var speaker) ? speaker : null;
                _orderAt = _time;
                _orderOnTime = accepted.OnTime;
                _orderLeft = OrderSeconds;
                if (_mark == Mark.None && _heardLeft > 0f && !_unrecognised)
                {
                    Stamp(Mark.Good);
                }

                break;
            case RoundEnded ended:
                _lastCallAt = -LastCallSeconds;
                _roundWon = ended.Won;
                _roundResult = Strings.Get(ended.Won ? Strings.UiRoundWon : Strings.UiRoundLost);
                // Labelled, so a lost round's points do not read as a reward for losing.
                _roundScore = Strings.Format(Strings.UiRoundPoints,
                    ("points", ended.RoundScore.ToString("+#,0;-#,0;0", System.Globalization.CultureInfo.InvariantCulture)));
                break;
            case ResetCompleted:
                _scoredThisTick = _foughtThisTick = false;
                _bonusId = null;
                _callPoints = _orderPoints = 0;
                _scoreShown = 0;
                System.Array.Clear(_wave);   // the trace of the last player's voice
                _lastCallAt = -LastCallSeconds;
                _score = "0";
                _heardLeft = _orderLeft = _popupLeft = _captionNewLeft = _captionOldLeft = 0f;
                break;
        }

        QueueRedraw();
    }

    public void Refresh(SessionView view)
    {
        Popup(view.Score);

        Visible = MapDraw.InMatch(view.Phase);
        var resolving = view.Phase == Phase.RoundResolve;
        if (resolving != _resolving)
        {
            _resolving = resolving;
            _resolveAt = _time;
            QueueRedraw();
        }

        var intro = view.Phase == Phase.RoundIntro;
        if (intro != _intro)
        {
            _intro = intro;
            _roundAt = _time;
            QueueRedraw();
        }

        if (view.RoundIndex != _roundIndex)
        {
            _roundIndex = view.RoundIndex;
            _round = Strings.Get(_roundIndex switch { 0 => Strings.UiRound1, 1 => Strings.UiRound2, _ => Strings.UiRound3 });
            QueueRedraw();
        }

        _total = view.Score.Total;

        var tenths = view.Phase == Phase.RoundLive && view.HitIn is { } hit ? Mathf.CeilToInt(Mathf.Max(0f, (float)hit) * 10f) : -1;
        if (tenths != _tenths)
        {
            _tenths = tenths;
            _hitIn = tenths < 0 ? "" : (tenths / 10f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
            QueueRedraw();
        }

        for (var i = 0; i < view.Bots.Count; i++)
        {
            var id = (int)view.Bots[i].Bot;
            var order = view.Bots[i].Order;
            if (order != _botOrderIds[id])
            {
                _botOrderIds[id] = order;
                _botOrders[id] = order is { } o ? OrderText(o) : "";
                _botChangedAt[id] = _time;
                QueueRedraw();
            }
        }

        var modeChanged = view.KeyboardMode != _keyboard;
        if (modeChanged)
        {
            _keyboard = view.KeyboardMode;
            QueueRedraw();
        }

        var first = view.Hints.Count > 0 ? view.Hints[view.Hints.Count - 1] : null;
        var second = view.Hints.Count > 1 ? view.Hints[view.Hints.Count - 2] : null;
        if (modeChanged || first != _hintFirstId || second != _hintSecondId)
        {
            _hintFirstId = first;
            _hintSecondId = second;
            _hintFirst = HintText(first);
            _hintSecond = HintText(second);
            QueueRedraw();
        }
    }

    public override void _Process(double delta)
    {
        var dt = (float)delta;
        _time += delta;
        var changed = Expire(ref _heardLeft, dt) | Expire(ref _orderLeft, dt)
            | Expire(ref _captionNewLeft, dt) | Expire(ref _captionOldLeft, dt);
        if (_popupLeft > 0f)
        {
            _popupLeft -= dt;
            changed = true; // it moves
        }

        // The score counts up to what Core reports, so a change is seen as a change.
        if (!Mathf.IsEqualApprox(_scoreShown, _total))
        {
            _scoreShown = Mathf.MoveToward(_scoreShown, _total, Mathf.Max(60f, Mathf.Abs(_total - _scoreShown) * 4f) * dt);
            _score = Mathf.RoundToInt(_scoreShown).ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
            changed = true;
        }

        // VERIFY IN GODOT: the Shell's push-to-talk device is mapped to the "ptt" action.
        var talking = Input.IsActionPressed(PlayerInput.Ptt);
        if (talking != _talking)
        {
            _talking = talking;
            _talkAt = _time;
            changed = true;
        }

        if (talking && !_keyboard)
        {
            _waveClock += dt;
            while (_waveClock >= WaveStep)
            {
                _waveClock -= WaveStep;
                System.Array.Copy(_wave, 1, _wave, 0, WaveBars - 1);
                _wave[WaveBars - 1] = MicLevel;
                changed = true;
            }
        }

        if (changed || Animating)
        {
            QueueRedraw();
        }
    }

    // Short moves after an event, and in voice mode the strip breathes; a keyboard HUD rests.
    private bool Animating =>
        !_keyboard || _talking || _voicePlaying || _time - _talkAt < 0.5 || _time - _heardAt < 0.5 || _time - _orderAt < 0.5
        || _time - _roundAt < 0.8 || _time - _resolveAt < 0.8 || _time - _lastCallAt < LastCallSeconds + 0.1 || (_tenths >= 0 && _tenths <= 30)
        || _time - System.Math.Max(System.Math.Max(_botChangedAt[0], _botChangedAt[1]), System.Math.Max(_botChangedAt[2], _botChangedAt[3])) < 0.6;

    // What Core added on this tick, by the change in its own sums; LastDelta holds only the latest of them.
    private void Popup(ScoreSheet score)
    {
        var call = _scoredThisTick ? score.CallPoints - _callPoints : 0;
        // The hit settles the rotation on the same sum, so on that tick a bonus cannot be told apart.
        var bonus = _bonusId is not null && !_foughtThisTick ? score.OrderPoints - _orderPoints : 0;
        _callPoints = score.CallPoints;
        _orderPoints = score.OrderPoints;
        var id = _bonusId;
        _scoredThisTick = _foughtThisTick = false;
        _bonusId = null;
        if (call + bonus == 0)
        {
            return;
        }

        _popupGain = call + bonus > 0;
        _popup = Signed(call + bonus);
        // With a call in the same breath the big number is the sum, so the reason names its own share.
        _popupReason = bonus <= 0 ? "" : call == 0 ? Strings.Get(id!) : Signed(bonus) + " " + Strings.Get(id!);
        _popupLeft = PopupSeconds;
        QueueRedraw();
    }

    private static string Signed(int points) => points.ToString("+0;-0", System.Globalization.CultureInfo.InvariantCulture);

    private static bool Expire(ref float left, float dt)
    {
        if (left <= 0f)
        {
            return false;
        }

        left -= dt;
        return left <= 0f;
    }

    // The enum names are the spoken forms of the orders.
    private static string OrderText(OrderId order) => order.ToString().Replace('_', ' ');

    private string HintText(string? hint) =>
        hint is null ? "" : hint.StartsWith("HINT_", System.StringComparison.Ordinal) || hint.StartsWith("UI_", System.StringComparison.Ordinal)
            ? Strings.Get(_keyboard ? Strings.ForKeyboard(hint) : hint)
            : hint;

    // A key press has no words to repeat, so show what the key meant.
    private static string HeardText(ParsedUtterance u)
    {
        if (u.RawText.Length > 0)
        {
            return u.RawText.ToUpperInvariant();
        }

        var zone = u.Zone is { } z ? Strings.Get("ZONE_" + z) : "";
        var count = u.Count is { } n ? n.ToString(System.Globalization.CultureInfo.InvariantCulture) + " " : "";
        var order = u.Order is { } o ? OrderText(o) : "";
        return (count + zone + " " + order).Trim().ToUpperInvariant();
    }

    private void Scored(CallRecord record)
    {
        Stamp(record.Verdict switch
        {
            CallVerdict.Correct => Mark.Good,
            CallVerdict.Adjacent => Mark.Close,
            _ => Mark.Bad,
        });
    }

    private void Stamp(Mark mark)
    {
        _mark = mark;
        if (_heard.Length > 0)
        {
            _heardLeft = HeardSeconds;
        }
    }
}
