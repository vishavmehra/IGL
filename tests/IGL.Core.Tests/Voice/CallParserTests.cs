using IGL.Core.Config;
using IGL.Core.Voice;

namespace IGL.Core.Tests.Voice;

public class CallParserTests
{
    private readonly Balance _cfg = new();

    // Expected is "count zone order" with "-" for none, or "?" for unrecognised.
    [Theory]
    // every zone in every spoken form and word order
    [InlineData("a long", "- A_LONG -")]
    [InlineData("long a", "- A_LONG -")]
    [InlineData("a short", "- A_SHORT -")]
    [InlineData("short a", "- A_SHORT -")]
    [InlineData("a site", "- A_SITE -")]
    [InlineData("a", "- A_SITE -")]
    [InlineData("on a", "- A_SITE -")]
    [InlineData("mid", "- MID -")]
    [InlineData("middle", "- MID -")]
    [InlineData("tower", "- TOWER -")]
    [InlineData("garden", "- GARDEN -")]
    [InlineData("b main", "- B_MAIN -")]
    [InlineData("main b", "- B_MAIN -")]
    [InlineData("b site", "- B_SITE -")]
    [InlineData("b", "- B_SITE -")]
    [InlineData("on b", "- B_SITE -")]
    [InlineData("vent", "- VENT -")]
    [InlineData("vents", "- VENT -")]
    [InlineData("the vent", "- VENT -")]
    // count before the zone
    [InlineData("one a long", "1 A_LONG -")]
    [InlineData("two long a", "2 A_LONG -")]
    [InlineData("three a short", "3 A_SHORT -")]
    [InlineData("four short a", "4 A_SHORT -")]
    [InlineData("five a site", "5 A_SITE -")]
    [InlineData("two a", "2 A_SITE -")]
    [InlineData("three on a", "3 A_SITE -")]
    [InlineData("four mid", "4 MID -")]
    [InlineData("two middle", "2 MID -")]
    [InlineData("solo tower", "1 TOWER -")]
    [InlineData("full garden", "5 GARDEN -")]
    [InlineData("two b main", "2 B_MAIN -")]
    [InlineData("stack main b", "5 B_MAIN -")]
    [InlineData("three b site", "3 B_SITE -")]
    [InlineData("four b", "4 B_SITE -")]
    [InlineData("one on b", "1 B_SITE -")]
    [InlineData("solo vent", "1 VENT -")]
    [InlineData("two vents", "2 VENT -")]
    [InlineData("five the vent", "5 VENT -")]
    [InlineData("full a", "5 A_SITE -")]
    [InlineData("stack mid", "5 MID -")]
    [InlineData("stack on a", "5 A_SITE -")]
    // count after the zone
    [InlineData("a long one", "1 A_LONG -")]
    [InlineData("long a two", "2 A_LONG -")]
    [InlineData("a short three", "3 A_SHORT -")]
    [InlineData("short a four", "4 A_SHORT -")]
    [InlineData("a site five", "5 A_SITE -")]
    [InlineData("a two", "2 A_SITE -")]
    [InlineData("on a three", "3 A_SITE -")]
    [InlineData("mid four", "4 MID -")]
    [InlineData("middle one", "1 MID -")]
    [InlineData("tower solo", "1 TOWER -")]
    [InlineData("garden full", "5 GARDEN -")]
    [InlineData("b main two", "2 B_MAIN -")]
    [InlineData("main b stack", "5 B_MAIN -")]
    [InlineData("b site three", "3 B_SITE -")]
    [InlineData("b two", "2 B_SITE -")]
    [InlineData("on b four", "4 B_SITE -")]
    [InlineData("vent five", "5 VENT -")]
    [InlineData("a long stack", "5 A_LONG -")]
    // the first count wins
    [InlineData("two three mid", "2 MID -")]
    [InlineData("one tower four", "1 TOWER -")]
    // fillers
    [InlineData("two enemies b main", "2 B_MAIN -")]
    [InlineData("one guy vent", "1 VENT -")]
    [InlineData("they're on b", "- B_SITE -")]
    [InlineData("enemy spotted mid", "- MID -")]
    [InlineData("three guys at tower", "3 TOWER -")]
    [InlineData("one enemy in garden", "1 GARDEN -")]
    [InlineData("there on a long", "- A_LONG -")]
    [InlineData("two on a short", "2 A_SHORT -")]
    [InlineData("one's mid", "- MID -")]
    [InlineData("enemies at a", "- A_SITE -")]
    [InlineData("a guy on vent", "- VENT -")]
    [InlineData("b enemies garden", "- GARDEN -")]
    // every order synonym
    [InlineData("rotate a", "- - ROTATE_A")]
    [InlineData("go a", "- - ROTATE_A")]
    [InlineData("stack a", "- - ROTATE_A")]
    [InlineData("everyone a", "- - ROTATE_A")]
    [InlineData("rotate b", "- - ROTATE_B")]
    [InlineData("go b", "- - ROTATE_B")]
    [InlineData("stack b", "- - ROTATE_B")]
    [InlineData("everyone b", "- - ROTATE_B")]
    [InlineData("hold", "- - HOLD")]
    [InlineData("stay", "- - HOLD")]
    [InlineData("wait", "- - HOLD")]
    [InlineData("push mid", "- - PUSH_MID")]
    [InlineData("push middle", "- - PUSH_MID")]
    [InlineData("take mid", "- - PUSH_MID")]
    [InlineData("fall back", "- - FALL_BACK")]
    [InlineData("retake", "- - FALL_BACK")]
    [InlineData("back", "- - FALL_BACK")]
    // orders take their words with them
    [InlineData("stack a site", "- - ROTATE_A")]
    [InlineData("stack a long", "- - ROTATE_A")]
    [InlineData("rotate b main", "- - ROTATE_B")]
    [InlineData("two push mid", "- - PUSH_MID")]
    [InlineData("long rotate b a", "- A_SITE ROTATE_B")]
    // several orders: longest, then first spoken
    [InlineData("rotate a rotate b", "- - ROTATE_A")]
    [InlineData("go b go a", "- - ROTATE_B")]
    [InlineData("hold fall back", "- - FALL_BACK")]
    [InlineData("wait hold", "- - HOLD")]
    // combined call and order
    [InlineData("two vent rotate b", "2 VENT ROTATE_B")]
    [InlineData("one mid hold", "1 MID HOLD")]
    [InlineData("rotate a two a long", "2 A_LONG ROTATE_A")]
    [InlineData("a hold", "- A_SITE HOLD")]
    [InlineData("hold b", "- B_SITE HOLD")]
    [InlineData("three b main fall back", "3 B_MAIN FALL_BACK")]
    [InlineData("tower push mid", "- TOWER PUSH_MID")]
    [InlineData("mid push mid", "- MID PUSH_MID")]
    [InlineData("four garden everyone b", "4 GARDEN ROTATE_B")]
    [InlineData("enemies b go a", "- B_SITE ROTATE_A")]
    // unknown words and odd input
    [InlineData("[unk] two b main", "2 B_MAIN -")]
    [InlineData("two [unk] mid [unk]", "2 MID -")]
    [InlineData("[unk] rotate a", "- - ROTATE_A")]
    [InlineData("banana garden", "- GARDEN -")]
    // a lone site letter beside a word outside the grammar is background talk (B-07); both
    // transcripts are what Vosk returned for "the weather is lovely today" and "the train leaves at seven"
    [InlineData("the [unk] two a", "?")]
    [InlineData("the [unk] a [unk]", "?")]
    [InlineData("[unk] b", "?")]
    [InlineData("two on a [unk]", "?")]
    [InlineData("hold [unk] a", "- - HOLD")]
    // only the lone letter needs a clean sentence
    [InlineData("[unk] a long", "- A_LONG -")]
    [InlineData("[unk] b site", "- B_SITE -")]
    [InlineData("[unk] a tower", "- TOWER -")]
    [InlineData("  Two   B\tMAIN ", "2 B_MAIN -")]
    [InlineData("Two, B main!", "2 B_MAIN -")]
    [InlineData("they\u2019re on B.", "- B_SITE -")]
    [InlineData("vent vent vent", "- VENT -")]
    // two-word zones are preferred, then the first spoken
    [InlineData("mid b main", "- B_MAIN -")]
    [InlineData("tower garden", "- TOWER -")]
    [InlineData("mid the vent", "- MID -")]
    // a lone letter yields to a named zone: "at" is often heard as "a"
    [InlineData("three a tower", "3 TOWER -")]
    [InlineData("three three a tower", "3 TOWER -")]
    [InlineData("two a garden", "2 GARDEN -")]
    [InlineData("one a mid", "1 MID -")]
    [InlineData("two a vent", "2 VENT -")]
    [InlineData("tower two b", "2 TOWER -")]
    [InlineData("", "?")]
    [InlineData("   ", "?")]
    [InlineData("[unk]", "?")]
    [InlineData("[unk] [unk]", "?")]
    [InlineData("?!.", "?")]
    [InlineData("hello there", "?")]
    [InlineData("two", "?")]
    [InlineData("stack", "?")]
    [InlineData("full enemies", "?")]
    [InlineData("enemy spotted", "?")]
    [InlineData("on", "?")]
    [InlineData("long", "?")]
    [InlineData("site", "?")]
    [InlineData("main", "?")]
    [InlineData("rotate", "?")]
    [InlineData("go", "?")]
    [InlineData("fall", "?")]
    [InlineData("an", "?")]
    [InlineData("a guy", "?")]
    [InlineData("b enemies", "?")]
    [InlineData("twob main", "?")]
    public void Parse_Phrase_ExtractsExpected(string text, string expected)
    {
        var u = CallParser.Parse(text, 0.9f, _cfg);

        Assert.Equal(expected, Describe(u));
        Assert.Equal(text, u.RawText);
        Assert.Equal(0.9f, u.Confidence);
    }

    [Theory]
    [InlineData(0f, "?")]
    [InlineData(0.54f, "?")]
    [InlineData(float.NaN, "?")]
    [InlineData(0.55f, "2 MID HOLD")]
    [InlineData(1f, "2 MID HOLD")]
    public void Parse_Confidence_GatesAtMinimum(float confidence, string expected) =>
        Assert.Equal(expected, Describe(CallParser.Parse("two mid hold", confidence, _cfg)));

    [Fact]
    public void Parse_ThresholdNotExactInFloat_AcceptsEqualValue() =>
        Assert.False(CallParser.Parse("mid", 0.7f, new Balance { MinConfidence = 0.7 }).Unrecognised);

    [Fact]
    public void Parse_VeryLongInput_StillExtracts() =>
        Assert.Equal("2 MID -", Describe(CallParser.Parse(
            string.Concat(Enumerable.Repeat("banana ", 2000)) + "two mid", 0.9f, _cfg)));

    private static string Describe(ParsedUtterance u)
    {
        if (!u.Unrecognised) return $"{u.Count?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "-"} {u.Zone?.ToString() ?? "-"} {u.Order?.ToString() ?? "-"}";
        Assert.Null(u.Count);
        Assert.Null(u.Zone);
        Assert.Null(u.Order);
        return "?";
    }
}
