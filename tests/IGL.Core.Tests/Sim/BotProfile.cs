namespace IGL.Core.Tests.Sim;

/// <summary>Which rounds a bot rotates early in.</summary>
internal enum OrderHabit
{
    Never,
    FirstRoundOnly,
    TwoOfThree,
    Every,
}

/// <summary>
/// One row of docs/testing.md section 4. The values after the doc's own columns fill gaps the doc leaves
/// open; they are settable so their influence on the targets can be measured.
/// </summary>
internal sealed record BotProfile(
    string Name, double Accuracy, double CountRate, double ReactionMean, double ReactionSd,
    OrderHabit Orders, double FakeRead)
{
    /// <summary>Chance of a late rotate in a round with no early one.</summary>
    public double LateRate { get; init; }

    public bool Speaks { get; init; } = true;

    /// <summary>Said once at the start of every round, with no information: the blind strategy.</summary>
    public string? Chant { get; init; }

    /// <summary>Set for the spammer only: seconds between random shouts.</summary>
    public double? SpamPeriod { get; init; }

    // Nobody starts speaking sooner than this after seeing something (simple reaction time).
    public double ReactionMin { get; init; } = 0.2;

    // A short call takes under a second to say, so the order is the next breath.
    public double OrderAfterCall { get; init; } = 0.8;

    // End of speech plus recogniser latency. Scoring uses the onset, so this only moves orders.
    public double SpeechDelay { get; init; } = 0.6;

    // A late player starts shouting when the on-screen countdown is here: inside the 5 s late band.
    public double LateOrderAtHitIn { get; init; } = 3.5;

    // A count is read off the same short flash as the zone, so it is taken to be equally reliable.
    public bool CountAlwaysRight { get; init; }

    // A wrong zone is any other zone; true makes the mistake a neighbouring zone instead.
    public bool NearMisses { get; init; }

    // A player who does not spot the fake calls what they see; false makes them stay quiet.
    public bool CallsUnreadFake { get; init; } = true;

    /// <summary>Says "push mid" on seeing an enemy in mid, then sends the squad to the site again.</summary>
    public bool PushesMid { get; init; }

    /// <summary>What a spammer shouts; null shouts a random zone.</summary>
    public string? SpamSays { get; init; }

    /// <summary>Novice only: whether the 30% late chance also spoils the first-round order.</summary>
    public bool FirstOrderCanBeLate { get; init; }

    public static BotProfile Silent { get; } =
        new("Silent", 0, 0, 0, 0, OrderHabit.Never, 0) { Speaks = false };

    public static BotProfile Novice { get; } =
        new("Novice", 0.60, 0, 1.8, 0.4, OrderHabit.FirstRoundOnly, 0) { LateRate = 0.30 };

    public static BotProfile Average { get; } = new("Average", 0.75, 0.5, 1.2, 0.3, OrderHabit.TwoOfThree, 0.30);

    public static BotProfile Gamer { get; } = new("Gamer", 0.90, 0.9, 0.8, 0.2, OrderHabit.Every, 0.60) { PushesMid = true };

    public static BotProfile Expert { get; } = new("Expert", 0.98, 1.0, 0.55, 0.1, OrderHabit.Every, 0.90) { PushesMid = true };

    public static BotProfile Retreater { get; } =
        new("Retreater", 0, 0, 0, 0, OrderHabit.Never, 0) { Speaks = false, Chant = "fall back" };

    public static BotProfile Spammer { get; } =
        new("Spammer", 0, 0, 0, 0, OrderHabit.Never, 0) { SpamPeriod = 0.8 };

    public static BotProfile PushMidSpammer { get; } =
        new("PushMidSpammer", 0, 0, 0, 0, OrderHabit.Never, 0) { SpamPeriod = 0.8, SpamSays = "push mid" };
}
