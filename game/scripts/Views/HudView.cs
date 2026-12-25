using Godot;
using IGL.Core.Config;
using IGL.Core.Rules;
using IGL.Core.Session;
using IGL.Core.Squad;
using IGL.Core.Voice;
using IGL.Game.Bridge;

namespace IGL.Game.Views;

/// <summary>Match HUD state. It repeats what Core reports and only formats it; drawing is in HudView.Draw.</summary>
public partial class HudView : Node2D, IGameView
{
    private const float HeardSeconds = 3f;
    private const float OrderSeconds = 2.2f;
    private const float PopupSeconds = 1.4f;
    private const float CaptionSeconds = 1.8f; // content.md 8

    private enum Mark { None, Good, Close, Bad }

    private IGameHost? _host;

    private string _round = "";
    private string _score = "0";
    private string _hitIn = "";
    private string _heard = "";
    private string _order = "";
    private string _popup = "";
    private string _captionNew = "";
    private string _captionOld = "";
    private string _speakerNew = "";
    private string _speakerOld = "";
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
                break;
            case CallScored scored:
                Scored(scored.Record);
                _scoredThisTick = true;
                break;
            case OrderAccepted accepted:
                _order = OrderText(accepted.Order) + "  ·  " + accepted.BotCallSign.ToUpperInvariant();
                _orderOnTime = accepted.OnTime;
                _orderLeft = OrderSeconds;
                if (_mark == Mark.None && _heardLeft > 0f && !_unrecognised)
                {
                    Stamp(Mark.Good);
                }

                break;
            case VoiceLineRequested line when line.Speaker != VoiceLines.Commander:
                _captionOld = _captionNew;
                _speakerOld = _speakerNew;
                _captionOldLeft = _captionNewLeft;
                _speakerNew = line.Speaker.ToUpperInvariant() + ":";
                _captionNew = Strings.Get(line.LineId);
                _captionNewLeft = CaptionSeconds;
                break;
            case RoundEnded ended:
                _roundWon = ended.Won;
                _roundResult = Strings.Get(ended.Won ? Strings.UiRoundWon : Strings.UiRoundLost);
                // Labelled, so a lost round's points do not read as a reward for losing.
                _roundScore = Strings.Format(Strings.UiRoundPoints,
                    ("points", ended.RoundScore.ToString("+0;-0;0", System.Globalization.CultureInfo.InvariantCulture)));
                break;
            case ResetCompleted:
                _scoredThisTick = false;
                _heardLeft = _orderLeft = _popupLeft = _captionNewLeft = _captionOldLeft = 0f;
                break;
        }

        QueueRedraw();
    }

    public void Refresh(SessionView view)
    {
        // LastDelta is what Core actually added, streak included; it is current on the tick of a call.
        if (_scoredThisTick)
        {
            _scoredThisTick = false;
            if (view.LastDelta != 0)
            {
                _popupGain = view.LastDelta > 0;
                _popup = view.LastDelta.ToString("+0;-0", System.Globalization.CultureInfo.InvariantCulture);
                _popupLeft = PopupSeconds;
                QueueRedraw();
            }
        }

        Visible = MapDraw.InMatch(view.Phase);
        var resolving = view.Phase == Phase.RoundResolve;
        if (resolving != _resolving)
        {
            _resolving = resolving;
            QueueRedraw();
        }

        if (view.RoundIndex != _roundIndex)
        {
            _roundIndex = view.RoundIndex;
            _round = Strings.Get(_roundIndex switch { 0 => Strings.UiRound1, 1 => Strings.UiRound2, _ => Strings.UiRound3 });
            QueueRedraw();
        }

        if (view.Score.Total != _total)
        {
            _total = view.Score.Total;
            _score = _total.ToString(System.Globalization.CultureInfo.InvariantCulture);
            QueueRedraw();
        }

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
        var changed = Expire(ref _heardLeft, dt) | Expire(ref _orderLeft, dt)
            | Expire(ref _captionNewLeft, dt) | Expire(ref _captionOldLeft, dt);
        if (_popupLeft > 0f)
        {
            _popupLeft -= dt;
            changed = true; // it moves
        }

        // VERIFY IN GODOT: the Shell's push-to-talk device is mapped to the "ptt" action.
        var talking = Input.IsActionPressed("ptt");
        if (talking != _talking)
        {
            _talking = talking;
            changed = true;
        }

        if (changed)
        {
            QueueRedraw();
        }
    }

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
