namespace IGL.Core.Tests.Golden;

/// <summary>Seed plus inputs must give the exact same event log (docs/testing.md section 3).</summary>
public sealed class GoldenTests
{
    [Theory]
    [InlineData("golden_perfect")]
    [InlineData("golden_silent")]
    [InlineData("golden_novice")]
    [InlineData("golden_friendlyfire")]
    [InlineData("golden_keyboard")]
    [InlineData("golden_staffreset")]
    public void Scenario_matches_golden(string name) => GoldenRunner.Verify(name);

    [Fact]
    public void Difference_names_the_first_differing_line()
    {
        string? message = GoldenRunner.FirstDifference(new[] { "a", "b", "c" }, new[] { "a", "x", "y" });

        Assert.Equal("first difference at event line 2\n  expected: b\n  actual:   x", message);
    }

    [Fact]
    public void Difference_reports_a_missing_line()
    {
        string? message = GoldenRunner.FirstDifference(new[] { "a", "b" }, new[] { "a" });

        Assert.Equal("first difference at event line 2\n  expected: b\n  actual:   <end of log>", message);
    }

    [Fact]
    public void Difference_ignores_carriage_returns() =>
        Assert.Null(GoldenRunner.FirstDifference(new[] { "a\r" }, new[] { "a" }));

    [Theory]
    [InlineData(null, null, false)]
    [InlineData("", null, false)]
    [InlineData("1", null, false)]
    [InlineData("golden_other", null, false)]
    [InlineData("golden_silent", null, true)]
    [InlineData("all", null, true)]
    [InlineData("all", "true", false)]
    public void Update_needs_a_named_opt_in_outside_ci(string? variable, string? ci, bool expected) =>
        Assert.Equal(expected, GoldenRunner.UpdateRequested("golden_silent", variable, ci));
}
