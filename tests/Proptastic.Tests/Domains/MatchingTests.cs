using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Proptastic.Choices;
using Proptastic.Tests.Isolation;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Domains;

/// <summary>Decision 42's <c>Strings().Matching(regex)</c>, read as .NET reads a regex: Rust's tests, ported.</summary>
public class MatchingTests
{
    private static readonly string[] Animals = ["cat", "dog", "bird", "fish"];

    private static readonly string[] Patterns =
    [
        @"[A-Z]{3}-\d{4}",
        @"^(cat|dog|bird)s?$",
        @"a+b*c?",
        @".*",
        @"[^""\\]*",
        @"\w+@\w+\.(com|org)",
        @"(?:ab|cd){2,4}",
        @"(?<year>\d{4})-(?'month'0[1-9]|1[0-2])",
        @"[\s\S]{0,3}",
        "\\x41\u00e9\\uD83D\\uDE00\\t\U0001F600",
        @"[a-c-]+",
        @"a{2}b{1,}c{0,2}?",
        @"[\D&]{1,2}",
        @"\.\[\]\(\)",
        @"[^a-z]",
        @"x|",
        @"[]a]",
        @"(|a)b",
        @"\W\S[a[bc]]",
        @"\Aab\z",
        @"\Aab\Z",
        @"[\uD000-\uE000]",
        @"a{,2}{",
        @"\u0041\101\cA\0",
    ];

    private static List<string> Drawn(string pattern, ulong seed) =>
        [.. Enumerable.Range(0, 500).Select(draw => Source.Random(seed + (ulong)draw).Draw(Strings().Matching(pattern)))];

    private static (string Text, string Choices) Replayed(string pattern, string choices)
    {
        var source = Source.Replay([.. choices.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(choice => new Choice(ulong.Parse(choice, CultureInfo.InvariantCulture), ulong.MaxValue))]);
        var text = source.Draw(Strings().Matching(pattern));
        return (text, source.Choices.Text);
    }

    private static string Repeated(string choices, int times) => string.Join(' ', Enumerable.Repeat(choices, times));

    private static string Shrunk(string pattern)
    {
        using var own = OwnFoldersAttribute.Fresh();
        return Assert.Throws<PropertyFailedException>(() =>
            ForAll(Strings().Matching(pattern)).Check(code => Assert.Empty(code))).Message;
    }

    private static string Refusal(string pattern) =>
        Assert.ThrowsAny<ArgumentException>(() => Strings().Matching(pattern)).Message;

    [Fact]
    public void Every_draw_matches_in_full()
    {
        foreach (var pattern in Patterns)
        {
            var whole = new Regex($@"\A(?:{pattern})\z");
            Assert.All(Drawn(pattern, 7), text => Assert.True(whole.IsMatch(text), $"{pattern} drew {text}"));
        }
    }

    [Fact]
    public void A_counterexample_shrinks_to_the_first_alternative_the_fewest_repeats_and_plain_characters()
    {
        Assert.Contains("code = \"AAA-0000\"\n", Shrunk(@"[A-Z]{3}-\d{4}"), StringComparison.Ordinal);
        Assert.Contains("code = \"cat\"\n", Shrunk("(cat|dog)s?"), StringComparison.Ordinal);
        Assert.Contains("code = \"a\"\n", Shrunk(@"[a-z]+\d*"), StringComparison.Ordinal);
        Assert.Contains("code = \"b\"\n", Shrunk("[^a]"), StringComparison.Ordinal);
    }

    [Fact]
    public void A_matchs_choices_are_its_alternatives_repeats_and_characters()
    {
        // Each character of a small class is one even choice among them, a literal's among one;
        // `\d` is .NET's decimal digits of the Basic Multilingual Plane.
        var digits = Enumerable.Range(0, 0x10000).Count(point => point is < 0xD800 or > 0xDFFF && char.IsDigit((char)point));
        Assert.Equal(("ZB-3", $"25/25 1/25 0/0 3/{digits - 1}"), Replayed(@"[A-Z]{2}-\d", "25 1 0 3"));
        // An alternative is one choice; a repeat with no most draws a flag before each past its least.
        Assert.Equal(("dogss", "1/1 0/0 0/0 0/0 1/1 0/0 1/1 0/0 0/1"), Replayed("(cat|dog)s*", "1 0 0 0 1 0 1 0 0"));
        Assert.Equal(("cat", "0/1 0/0 0/0 0/0 0/1"), Replayed("(cat|dog)s*", ""));
    }

    [Fact]
    public void A_repeat_draws_its_least_and_with_no_most_at_most_100_more()
    {
        Assert.Equal("aaaaa", Replayed("a{3,5}", Repeated("1", 9)).Text);
        Assert.Equal(("aa", "0/0 0/0 0/1"), Replayed("a{2,}", ""));
        Assert.Equal(102, Replayed("a{2,}", Repeated("1 0", 300)).Text.Length);
        Assert.Equal(101, Replayed("a+", Repeated("0 1", 300)).Text.Length);
        Assert.Equal("aa", Replayed("a*?a", Repeated("1 0", 1)).Text);
    }

    [Fact]
    public void A_large_class_leans_as_strings_do_and_a_middling_one_draws_by_code_point()
    {
        // `.` and `[^a]` hold most of what a class can: the character strings' order draws, or the next held.
        const int placeOfNewline = 95 + 10;
        Assert.Equal("a", Replayed(".", "0").Text);
        Assert.Equal("\v", Replayed(".", placeOfNewline.ToString(CultureInfo.InvariantCulture)).Text);
        Assert.Equal("b", Replayed("[^a]", "0").Text);
        // A character past the Basic Multilingual Plane, which no class holds, comes round to the start.
        Assert.Equal("a", Replayed("[^\uFFFF]", "1112063").Text);
        Assert.Equal("a", Replayed(".", "70000").Text);
        // At random they lean to the edges, as strings do: one character in four.
        var edges = Drawn(".", 3).Count(text => text.Any(each => !char.IsAsciiLetterOrDigit(each)));
        Assert.True(edges > 125, $"{edges}");
        // `[0-9\u4e00-\u9fff]` holds too few for that and too many to list: it draws by code point, `0` first.
        Assert.Equal("0", Replayed(@"[0-9\u4e00-\u9fff]", "0").Text);
        Assert.Equal("\u4e00", Replayed(@"[0-9\u4e00-\u9fff]", "10").Text);
    }

    [Fact]
    public void A_class_of_up_to_4096_is_listed_simplest_first_and_one_of_most_of_them_leans()
    {
        // In strings' order, `a` comes before `0`, though not by code point.
        Assert.Equal("a", Replayed("[0a]", "0").Text);
        Assert.Equal(("a", "0/4095"), Replayed(@"[\u0000-\u0FFF]", "0"));
        Assert.Equal(("\0", "0/4096"), Replayed(@"[\u0000-\u1000]", "0"));
        // Half of the Basic Multilingual Plane, the surrogates aside, is most of what a class can hold.
        Assert.Equal("a", Replayed(@"[\u0000-\u7BFF]", "0").Text);
        Assert.Equal("\0", Replayed(@"[\u0000-\u7BFE]", "0").Text);
        // A character at the end of one of its ranges is held.
        Assert.Equal("a", Replayed("[^b]", "0").Text);
    }

    [Fact]
    public void A_class_leaves_out_the_surrogates_and_a_pair_is_its_one_character()
    {
        Assert.Equal(("\uE000", "1/1"), Replayed(@"[\uD7FF-\uE000]", "1"));
        Assert.Equal(("\U0001F600", ""), Replayed(@"\uD83D\uDE00", ""));
        Assert.Equal(("\U0001F600", ""), Replayed("\U0001F600", ""));
    }

    [Fact]
    public void Each_alternative_is_as_likely_as_another()
    {
        var animals = Drawn("cat|dog|bird|fish", 0x5eed);
        Assert.All(Animals, animal => Assert.InRange(animals.Count(drawn => drawn == animal), 90, 159));
    }

    [Fact]
    public void A_repeat_with_no_most_is_about_seven_more() =>
        Assert.InRange(Drawn("a*", 0x5eed).Average(text => text.Length), 5.5, 8.5);

    [Theory]
    [InlineData("(?=a)a", "a lookaround, (?=, at 0")]
    [InlineData("a(?<!a)b", "a lookaround, (?<!, at 1")]
    [InlineData("a(?!b)", "a lookaround, (?!, at 1")]
    [InlineData(@"(a)\1", @"a back reference, \1, at 3")]
    [InlineData(@"(?<x>a)\k<x>", @"a back reference, \k<x>, at 7")]
    [InlineData(@"\bword", @"a boundary, \b, at 0")]
    [InlineData(@"a\B", @"a boundary, \B, at 1")]
    [InlineData("(?i)abc", "a flag, (?i), at 0")]
    [InlineData("(?i:a)", "a flag, i, at 2")]
    [InlineData("(?>a)", "an atomic group, (?>, at 0")]
    [InlineData("(?(a)a|b)", "a conditional, (?(, at 0")]
    [InlineData("(?<x-y>a)", "a balancing group, (?<x-y>, at 0")]
    [InlineData("a(?#note)", "a comment, (?#note), at 1")]
    [InlineData(@"\p{L}", @"a Unicode property, \p{L}, at 0")]
    [InlineData(@"[a\p{L}]", @"a Unicode property, \p{L}, at 2")]
    [InlineData(@"a|\b", @"a boundary, \b, at 2")]
    [InlineData(@"(\b)*", @"a boundary, \b, at 1")]
    [InlineData("[a-z-[b]]", "a class subtraction, -[b], at 4")]
    [InlineData("a^b", "an anchor inside the expression, ^, at 1")]
    [InlineData("(a$)", "an anchor inside the expression, $, at 2")]
    [InlineData("\u00e9$b", "an anchor inside the expression, $, at 1")]
    [InlineData(@"a\Gb", @"an anchor inside the expression, \G, at 1")]
    [InlineData("a{2}{3}", "a quantifier on a quantifier, {3}, at 4")]
    [InlineData("a+*", "a quantifier on a quantifier, *, at 2")]
    [InlineData("a??+", "a quantifier on a quantifier, +, at 3")]
    public void What_doesnt_draw_a_character_is_refused_by_name(string pattern, string what) =>
        Assert.Equal($"proptastic: Matching() can't draw {what} in {pattern}", Refusal(pattern));

    [Fact]
    public void A_class_that_holds_no_character_is_refused() =>
        Assert.Equal(@"proptastic: Matching() can't draw a class that holds no character in [^\s\S]", Refusal(@"[^\s\S]"));

    [Fact]
    public void An_expression_dotnet_cant_compile_is_refused_with_its_reason()
    {
        var reason = Assert.ThrowsAny<ArgumentException>(() => new Regex("[a-")).Message;
        Assert.Equal($"proptastic: Matching() needs a regular expression: {reason}", Refusal("[a-"));
        Assert.StartsWith("proptastic: Matching() needs a regular expression: ", Refusal("(a"), StringComparison.Ordinal);
        Assert.StartsWith("proptastic: Matching() needs a regular expression: ", Refusal("a)"), StringComparison.Ordinal);
    }

    [Fact]
    public void A_strings_bounds_or_alphabet_cant_be_mixed_with_a_regex()
    {
        const string refused = "proptastic: Matching() sets a string's length and characters itself: call it on Strings() alone.";
        Assert.Equal(refused, Assert.Throws<ArgumentException>(() => Strings().OfLength(atMost: 3).Matching("a+")).Message);
        Assert.Equal(refused, Assert.Throws<ArgumentException>(() => Strings().From("ab").Matching("a+")).Message);
    }

    [Fact]
    public void A_draw_the_regex_doesnt_match_is_a_bug_that_stops_the_run()
    {
        var matching = new Matching("a");
        Assert.Equal("a", matching.Checked("a"));
        Assert.Equal(
            "proptastic: Matching() drew \"b\\n\", which a doesn't match: a bug in proptastic.",
            Assert.Throws<InvalidOperationException>(() => matching.Checked("b\n")).Message);
    }
}
