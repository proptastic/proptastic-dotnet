using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Proptastic.Running;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Running;

/// <summary><c>Require</c>: a run fails when a label is surely rarer than asked, passes when it surely isn't, and says it's incomplete when it can't tell (decisions 45 and 107).</summary>
public class RequireTests
{
    private const string OneInEleven =
        "  incomplete: \"one in eleven\" in 581 of 6,400 tries (9.08%), needs 10%\n"
        + "     leaning: neither way yet; a call needs 1 in 1,000,000,000\n";

    private static string Kept => Settings.Said("PROPTASTIC_DIR")!;

    private static IDisposable With(string variable, string value) =>
        Settings.Within(new Dictionary<string, string> { ["PROPTASTIC_DIR"] = Kept, [variable] = value });

    private static string Printed(Action property)
    {
        using var @out = new StringWriter();
        using (Proptastic.Running.Printed.To(@out, TextWriter.Null))
        {
            property();
        }
        return @out.ToString().ReplaceLineEndings("\n");
    }

    /// <summary>A property whose every eleventh check holds "one in eleven": about 9.1%, a hair above the line of 9%.</summary>
    private static int EveryEleventh(string test)
    {
        var tries = 0;
        ForAll(Integers().AtLeast(0).AtMost(1)).Seed(0x5eed).Allow("nondeterministic", "counts its checks").Check(flag => Require(10, ++tries % 11 == 0, "one in eleven"), test);
        return tries;
    }

    [Fact]
    public void A_share_at_least_the_one_asked_for_passes()
    {
        var tries = 0;
        ForAll(Integers().AtLeast(1).AtMost(4)).Seed(0x5eed).Allow("nondeterministic", "counts its checks").Check(number =>
        {
            tries++;
            Require(10, number == 2, "two");
        });
        Assert.Equal(400, tries);
    }

    [Fact]
    public void A_share_surely_below_the_one_asked_for_fails_saying_how_to_draw_it()
    {
        var failure = Assert.Throws<PropertyFailedException>(
            () => ForAll(Integers().AtLeast(1).AtMost(1000)).Seed(0x5eed).Check(number => Require(10, number == 500, "five hundred"), "Rare")).Message;
        Assert.StartsWith("Rare covered too little in ", failure, StringComparison.Ordinal);
        Assert.Contains("too rare: \"five hundred\" in ", failure, StringComparison.Ordinal);
        Assert.Contains(", needs 10%", failure, StringComparison.Ordinal);
        Assert.Contains(
            "\n  ! draw it more often: Weighted(…), .Edges(…), AverageSize(…) or a domain of its own\n"
            + "    or check one input you know every run: .Example(…), in place of Require\n",
            failure,
            StringComparison.Ordinal);
        Assert.Contains("\n\n  classify ", failure, StringComparison.Ordinal);
        Assert.DoesNotContain(".Seed(", failure, StringComparison.Ordinal);
    }

    [Fact]
    public void A_share_at_the_line_draws_up_to_the_cap_then_is_incomplete()
    {
        var tries = 0;
        var printed = Printed(() => tries = EveryEleventh("Eleven"));
        Assert.Equal(6400, tries);
        Assert.StartsWith("Eleven passed, but its coverage is incomplete after 6,400 tries (seed 0x5eed)\n" + OneInEleven, printed, StringComparison.Ordinal);
        Assert.Contains(
            "\n  ! more tries settle it, .Tries(…), and so does drawing it more often: Weighted(…), .Edges(…),\n"
            + "    AverageSize(…), or a share asked for that the tries clear\n"
            + "  ! PROPTASTIC_INCOMPLETE=fail fails the property on it, as for CI",
            printed,
            StringComparison.Ordinal);
        var incomplete = JsonNode.Parse(File.ReadAllText(Assert.Single(Directory.GetFiles(Path.Combine(Kept, "events")))))!["incomplete"]!;
        Assert.Equal(
            """[{"label":"one in eleven","held":581,"tries":6400,"needs":10,"leans":"neither","chance":1,"certainty":1E-09}]""",
            incomplete.ToJsonString());
    }

    [Fact]
    public void An_incomplete_share_fails_when_asked()
    {
        using var said = With("PROPTASTIC_INCOMPLETE", "fail");
        var thrown = Assert.Throws<PropertyFailedException>(() => EveryEleventh("Eleven"));
        Assert.Equal(["one in eleven"], Files.InconclusiveTests.Told("coverage", thrown)["names"]!.AsArray().Select(name => (string)name!));
        var failure = thrown.Message;
        Assert.StartsWith("Eleven failed: its coverage is incomplete after 6,400 tries (seed 0x5eed)\n" + OneInEleven, failure, StringComparison.Ordinal);
        Assert.Contains("\n  classify ", failure, StringComparison.Ordinal);
        Assert.DoesNotContain("PROPTASTIC_INCOMPLETE=fail", failure, StringComparison.Ordinal);
    }

    [Fact]
    public void A_looser_certainty_is_told_sooner()
    {
        using var said = With("PROPTASTIC_CERTAINTY", "0.05");
        var tries = 0;
        ForAll(Integers().AtLeast(0).AtMost(1)).Seed(0x5eed).Allow("nondeterministic", "counts its checks").Check(flag => Require(10, ++tries % 5 == 0, "one in five"));
        Assert.Equal(100, tries);
    }

    [Fact]
    public void One_label_asks_for_one_share()
    {
        var refused = Assert.Throws<ArgumentException>(() => ForAll(Integers()).Check(number =>
        {
            Require(10, number > 0, "positive");
            Require(20, number > 0, "positive");
        }));
        Assert.Equal("Require asked for \"positive\" at 10% and at 20%: one share for each label", refused.Message);
    }

    [Fact]
    public void A_share_is_above_0_and_at_most_100()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Require(0, true, "none"));
        Assert.Throws<ArgumentOutOfRangeException>(() => Require(101, true, "all"));
    }

    [Fact]
    public void The_line_is_nine_tenths_of_the_share_asked_with_seven_looks()
    {
        Assert.Equal((0.9, 64, 7), (Coverage.Tolerance, Coverage.More, Coverage.Looks));
    }

    [Fact]
    public void None_held_in_a_hundred_is_the_chance_none_would()
    {
        Assert.Equal(Math.Pow(0.91, 100), Coverage.Chance(0, 100, 0.09), 1e-15);
        Assert.Equal(1.0, Coverage.Chance(9, 100, 0.09));
    }

    [Fact]
    public void None_held_in_a_hundred_is_too_rare_only_at_a_looser_certainty()
    {
        Assert.Equal(Standing.Enough, Coverage.StandingOf(50, 100, 0.10, 1e-9));
        Assert.Equal(Standing.Unsure, Coverage.StandingOf(0, 100, 0.10, 1e-9));
        Assert.Equal(Standing.TooRare, Coverage.StandingOf(0, 100, 0.10, 1e-3));
        Assert.Equal(Standing.TooRare, Coverage.StandingOf(0, 400, 0.10, 1e-9));
    }

    [Theory]
    [InlineData(0.07125, "7.12")]
    [InlineData(0.1, "10")]
    [InlineData(581.0 / 6400, "9.08")]
    [InlineData(0.0, "0")]
    [InlineData(1.0, "100")]
    [InlineData(0.000125, "0.0125")]
    public void A_share_is_said_to_three_figures_from_its_exact_value(double share, string said)
    {
        Assert.Equal(said, Proptastic.Report.Shares.Exact(share));
    }

    [Theory]
    [InlineData(1e-9, "1,000,000,000")]
    [InlineData(1.0 / 2150, "2,100")]
    [InlineData(0.05, "20")]
    [InlineData(1.0, "1")]
    [InlineData(0.3, "3")]
    public void A_chance_is_one_in_so_many_to_two_figures_rounded_down(double chance, string times)
    {
        Assert.Equal(times, Proptastic.Report.Shares.Times(chance));
    }

    [Theory]
    [InlineData(0.25, "0.3")]
    [InlineData(0.15, "0.2")]
    [InlineData(71.0, "71.0")]
    [InlineData(0.0, "0.0")]
    [InlineData(100.0, "100.0")]
    [InlineData(9.0625, "9.1")]
    public void A_table_share_is_rounded_half_up_from_its_shortest_form(double share, string said)
    {
        Assert.Equal(said, Proptastic.Report.Shares.OnePlace(share));
    }
}
