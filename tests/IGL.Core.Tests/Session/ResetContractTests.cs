using System.Collections;
using System.Reflection;
using IGL.Core.Infra;
using IGL.Core.Session;

namespace IGL.Core.Tests.Session;

public sealed class ResetContractTests
{
    private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    public static TheoryData<Phase> AllPhases()
    {
        var data = new TheoryData<Phase>();
        foreach (Phase phase in Enum.GetValues<Phase>())
        {
            data.Add(phase);
        }

        return data;
    }

    [Fact]
    public void StateEqualsFresh()
    {
        var rig = new Rig();
        rig.DriveTo(Phase.RoundLive);
        rig.Say(Rig.Words(rig.NextReveal().Reveal.Source.Zone));
        rig.Say("rotate b");
        rig.RunUntil(Phase.LeaderboardShow);
        Assert.NotEmpty(Differences(Fresh(rig), rig.State));   // the comparison really sees a played session

        rig.RunUntil(Phase.Attract);

        Assert.Empty(Differences(Fresh(rig), rig.State));
    }

    [Theory]
    [MemberData(nameof(AllPhases))]
    public void ResetFromEveryPhase(Phase phase)
    {
        var rig = new Rig();
        rig.DriveTo(phase);
        ulong seed = rig.State.Seed;

        var events = rig.Staff(StaffCommandId.Reset);

        Assert.Single(events.OfType<ResetCompleted>());
        Assert.Equal(Phase.Attract, rig.Phase);
        Assert.Equal(SeededRng.Mix(seed), rig.State.Seed);
        Assert.Empty(Differences(Fresh(rig), rig.State));
    }

    /// <summary>State kept on the engine instead of SessionState would survive a reset.</summary>
    [Fact]
    public void The_state_object_is_the_only_mutable_engine_field()
    {
        var mutable = typeof(SessionEngine).GetFields(Instance).Where(f => !f.IsInitOnly).Select(f => f.Name);

        Assert.Equal(new[] { "_state" }, mutable);
    }

    private static SessionState Fresh(Rig rig) =>
        new(rig.Cfg, rig.State.Seed, new SeededRng(rig.State.Seed), rig.State.KeyboardMode);

    private static List<string> Differences(object fresh, object actual)
    {
        var found = new List<string>();
        Compare(fresh, actual, "state", found);
        return found;
    }

    // Walks every field, so a new SessionState field is covered without touching this test.
    private static void Compare(object? a, object? b, string path, List<string> found)
    {
        if (a is null || b is null || a.GetType() != b.GetType())
        {
            if (a is not null || b is not null)
            {
                found.Add(path);
            }

            return;
        }

        Type type = a.GetType();
        if (type.IsPrimitive || type.IsEnum || a is string)
        {
            if (!a.Equals(b))
            {
                found.Add(path);
            }

            return;
        }

        if (a is IEnumerable left)
        {
            object?[] x = left.Cast<object?>().ToArray();
            object?[] y = ((IEnumerable)b).Cast<object?>().ToArray();
            if (x.Length != y.Length)
            {
                found.Add(path);
                return;
            }

            for (int i = 0; i < x.Length; i++)
            {
                Compare(x[i], y[i], $"{path}[{i}]", found);
            }

            return;
        }

        for (Type? t = type; t is not null && t != typeof(object); t = t.BaseType)
        {
            foreach (FieldInfo field in t.GetFields(Instance | BindingFlags.DeclaredOnly))
            {
                Compare(field.GetValue(a), field.GetValue(b), $"{path}.{field.Name}", found);
            }
        }
    }
}
