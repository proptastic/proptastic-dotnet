using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Proptastic.Running;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Report;

/// <summary>A failure leads with the statement of the test it failed at, and its file and line (decision 191).</summary>
public partial class SourceLineTests
{
    private static string Lead(Action property) =>
        Assert.Throws<PropertyFailedException>(property).Message.ReplaceLineEndings("\n").Split('\n')[0];

    /// <summary>The contract's <c>output.sourceLine</c> pattern.</summary>
    [GeneratedRegex("^\u21b3 \\S.* {3}[^\\s:/\\\\]+:[1-9][0-9]*$")]
    private static partial Regex Shape();

    private static KeyValuePair<string, int> Pair(int number) => new("a", number);

    private static void Holds(bool holds) => Assert.True(holds, "it doesn't hold");

    [Fact]
    public void An_expression_lambdas_assertion_is_the_statement()
    {
        var lead = Lead(() => ForAll(Integers()).Seed(1).Check(number => Assert.True(number < 100)));
        Assert.Matches(Shape(), lead);
        Assert.StartsWith("↳ Assert.True(number < 100)   SourceLineTests.cs:", lead, StringComparison.Ordinal);
    }

    [Fact]
    public void A_statement_over_lines_is_joined_without_its_comments_or_semicolon()
    {
        var lead = Lead(() => ForAll(Lists(Integers())).Seed(1).Check(numbers =>
        {
            var sorted = numbers.Order().ToList();
            Assert.Equal(
                numbers.Count, // the size it had
                sorted.Distinct().Count());
        }));
        Assert.StartsWith("↳ Assert.Equal(numbers.Count, sorted.Distinct().Count())   SourceLineTests.cs:", lead, StringComparison.Ordinal);
    }

    [Fact]
    public void Type_arguments_with_a_comma_dont_end_the_statement()
    {
        var lead = Lead(() => ForAll(Integers()).Seed(1).Check(number =>
            Assert.Equal<KeyValuePair<string, int>>(Pair(0), Pair(number))));
        Assert.StartsWith("↳ Assert.Equal<KeyValuePair<string, int>>(Pair(0), Pair(number))   SourceLineTests.cs:", lead, StringComparison.Ordinal);
    }

    [Fact]
    public void A_line_too_wide_is_cut_so_the_place_shows()
    {
        using var said = Settings.Within(new Dictionary<string, string> { ["COLUMNS"] = "40" });
        var lead = Lead(() => ForAll(Integers()).Seed(1).Check(number => Assert.True(number < 100 && number > -1_000_000_000)));
        Assert.True(lead.Length <= 40, lead);
        Assert.Matches("^↳ Assert.True\\(n[^ ]*…   SourceLineTests.cs:[0-9]+$", lead);
    }

    [Fact]
    public void A_failure_in_a_helper_of_another_class_leads_with_the_tests_own_call()
    {
        var lead = Lead(() => ForAll(Integers()).Seed(1).Check(number => Elsewhere.Small(number)));
        Assert.StartsWith("↳ Elsewhere.Small(number)   SourceLineTests.cs:", lead, StringComparison.Ordinal);
    }

    [Fact]
    public void A_helper_in_the_tests_class_is_the_highest_frame_its_own()
    {
        var lead = Lead(() => ForAll(Integers()).Seed(1).Check(number => Holds(number < 100)));
        Assert.StartsWith("↳ Assert.True(holds, \"it doesn't hold\")   SourceLineTests.cs:", lead, StringComparison.Ordinal);
    }

    [Fact]
    public void A_failure_proptastic_raises_itself_has_none()
    {
        var failure = Assert.Throws<PropertyFailedException>(
            () => ForAll(Integers().AtLeast(1).AtMost(20)).Exhaustively().Check(number => Require(10, number == 1, "one"))).Message;
        Assert.DoesNotContain("↳", failure, StringComparison.Ordinal);
    }

    [Fact]
    public void An_invisible_character_is_escaped() =>
        Assert.Contains(
            "\"a\\u202eb\"",
            Lead(() => ForAll(Integers()).Seed(1).Check(number => Assert.Equal("a\u202eb", number.ToString(System.Globalization.CultureInfo.InvariantCulture)))),
            StringComparison.Ordinal);

    [Fact]
    public void The_events_report_has_no_lead()
    {
        var failure = Assert.Throws<PropertyFailedException>(() => ForAll(Integers()).Seed(1).Check(number => Assert.True(number < 100)));
        Assert.StartsWith("↳ ", failure.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("↳", failure.Report(), StringComparison.Ordinal);
    }
}

/// <summary>A helper outside the test's class, whose lines aren't the test's own.</summary>
internal static class Elsewhere
{
    internal static void Small(int number) => Assert.True(number < 100);
}
