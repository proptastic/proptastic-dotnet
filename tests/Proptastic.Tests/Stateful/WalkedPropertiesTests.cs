using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json.Nodes;
using Proptastic.Running;
using Proptastic.Tests.Specs;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Stateful;

/// <summary>A property whose runs walk on: what it counts, and the failure it shows (decision 225).</summary>
public class WalkedPropertiesTests
{
    private sealed class Dial
    {
        internal int At { get; set; }
    }

    /// <summary>
    /// A dial of 400 places turned by up to 299: 120,000 ways, so the last 20,000 are walked, and
    /// the places from 300 on are two turns in. <paramref name="turned"/> is told the place before
    /// each turn, and by how much.
    /// </summary>
    private static Steps<Dial> Turns(Action<int, int> turned, int places = 400, int most = 299) =>
        Steps(() => new Dial()).Step("turn", Integers().AtLeast(0).AtMost(most), (dial, by) =>
        {
            turned(dial.At, by);
            dial.At = (dial.At + by) % places;
        });

    private static StatefulProperty<Dial> OfDial(Action<int, int> turned) => ForAll(Turns(turned)).InEveryState(dial => dial.At).Limit(200_000);

    /// <summary>Two runs of no steps, each way on, and the runs that go on from 334 others, the last begun before there had been 100,000.</summary>
    private const int Dialled = 2 + 120_000 + (334 * 300);

    /// <summary>The event of the one check this test made.</summary>
    private static JsonNode Event() =>
        JsonNode.Parse(File.ReadAllText(Assert.Single(Directory.GetFiles(Path.Combine(Settings.Said("PROPTASTIC_DIR")!, "events")))))!;

    /// <summary>What a pass of <paramref name="property"/> prints, its labels' counts among it.</summary>
    private static string Counted(StatefulProperty<Dial> property)
    {
        var said = new StringWriter();
        using (Settings.Within(new Dictionary<string, string> { ["PROPTASTIC_STATISTICS"] = "on" }))
        using (Printed.To(said, TextWriter.Null))
        {
            property.Check("Turned");
        }
        return said.ToString().ReplaceLineEndings("\n");
    }

    private static string Failure(StatefulProperty<Dial> property) => Assert.Throws<PropertyFailedException>(() => property.Check("Turned")).Message;

    [Fact]
    public void A_run_that_walks_counts_as_one_for_each_way()
    {
        var taken = 0;
        OfDial((_, _) => taken++).Check("Turned");
        Assert.Equal(Dialled, (int)Event()["tries"]!);
        // each run from the start, 570,000: few ways are left past 100,000, and none far in; and
        // those of runs made twice, to check they go the same
        Assert.Equal(565_584 + 26, taken);
    }

    [Fact]
    public void A_run_isnt_walked_on_once_one_has_marked_a_label()
    {
        var taken = 0;
        OfDial((at, by) =>
        {
            taken++;
            if (at == 1)
            {
                Classify(by >= 100, "far");
            }
        }).Check("Turned");
        Assert.Equal(570_000 + 26, taken);
    }

    [Fact]
    public void A_far_failure_is_shown_in_the_fewest_steps()
    {
        var failure = Failure(OfDial((at, by) => Assert.False(at == 398 && by == 7, "sticks")));
        Assert.Contains("1. turn(99)", failure, StringComparison.Ordinal);
        Assert.Contains("3. turn(7)", failure, StringComparison.Ordinal);
        Assert.DoesNotContain("4. ", failure, StringComparison.Ordinal);
        // the 398 places before it take 119,400 ways, and it 7: the rest walks took past it
        Assert.Contains("failed after 119,476 tries", failure, StringComparison.Ordinal);
    }

    [Fact]
    public void A_label_first_marked_by_a_walk_is_counted_run_by_run()
    {
        var said = Counted(OfDial((at, by) =>
        {
            if (at >= 398)
            {
                Classify(by < 100, "far");
            }
        }));
        // each way on from the last two places, which no run compared passes
        Assert.Matches(@"\n  far +200 ", said);
        Assert.Equal(Dialled, (int)Event()["tries"]!);
    }

    [Fact]
    public void A_label_the_state_marks_is_counted_for_a_run_that_ends_there_not_one_that_passes()
    {
        var turns = Steps(() => new Dial()).Step("turn", Integers().AtLeast(0).AtMost(299), (dial, by) =>
            dial.At = dial.At == 398 && by == 7 ? 999 : (dial.At + by) % 400);
        var said = Counted(ForAll(turns).InEveryState(dial =>
        {
            if (dial.At == 999)
            {
                Classify(true, "off the dial");
            }
            return dial.At;
        }).Limit(200_000));
        // one way leads there, a walk's, and the 300 on from there pass through
        Assert.Matches(@"\n  off the dial +1 ", said);
    }

    [Fact]
    public void Of_failures_only_walks_meet_the_first_is_shown()
    {
        var failed = new List<int>();
        var sticks = Turns((at, by) =>
        {
            if (by == 1 && at is 5 or 20 && !failed.Contains(at))
            {
                failed.Add(at);
                throw new InvalidOperationException($"sticks at {at}");
            }
        }, 40, 2);
        Assert.Contains("sticks at 5", Failure(ForAll(sticks).InEveryState(dial => dial.At) with { WalksAfter = 0 }), StringComparison.Ordinal);
        Assert.Equal([5, 20], failed);
    }

    [Fact]
    public void A_budget_spent_once_a_walk_failed_ends_the_search_as_it_did()
    {
        var slept = 0;
        var sticks = Turns((at, by) =>
        {
            if (at == 5 && by == 1)
            {
                System.Threading.Thread.Sleep(slept++ == 0 ? 1100 : 0);
                throw new InvalidOperationException("sticks");
            }
        }, 40, 2);
        using var said = Settings.Within(new Dictionary<string, string> { ["PROPTASTIC_BUDGET"] = "1s" });
        // the tries it had made, not those a run straight to it would take
        Assert.Contains("failed after 14 tries", Failure(ForAll(sticks).InEveryState(dial => dial.At) with { WalksAfter = 0 }), StringComparison.Ordinal);
    }

    /// <summary>How many steps visiting every state of a counter to 8 takes, following its spec.</summary>
    private static int Followed(int walksAfter)
    {
        var taken = 0;
        var counts = Steps(() => new Specs.Count())
            .Step("increment", count => (count.Value, taken) = (count.Value + 1, taken + 1)).When(count => count.Value < 8)
            .Step("reset", count => (count.Value, taken) = (0, taken + 1));
        TracesTests.Followed(ForAll(counts).InEveryState(count => count.Value) with { WalksAfter = walksAfter }, TracesTests.Counted("Fixtures/models/tla/Counter.dot"));
        return taken;
    }

    /// <summary>The spec follows each run from its start, a step at a time, so none goes on for another.</summary>
    [Fact]
    public void No_run_that_follows_a_spec_walks_on() => Assert.Equal(Followed(int.MaxValue), Followed(0));

    /// <summary>A step's draw that's rejected as the run goes ends it there: it's a way that leads nowhere, not one to where the run was.</summary>
    [Fact]
    public void A_draw_rejected_as_the_run_goes_isnt_an_end()
    {
        var turns = Steps(() => new Dial())
            .Step("turn", FromState((Dial dial) => Integers().AtLeast(0).AtMost(3).Map(by =>
            {
                Assume(by != dial.At);
                return by;
            })), (dial, by) => dial.At = by);
        var said = new StringWriter();
        using (Printed.To(said, TextWriter.Null))
        {
            ForAll(turns).InEveryState(dial => dial.At).Check("Turned");
        }
        Assert.StartsWith("Turned passed in every state: 4, the furthest 1 step in", said.ToString(), StringComparison.Ordinal);
    }

    /// <summary>A step is written only once a run fails, but as it was drawn, whatever it did to its argument.</summary>
    [Fact]
    public void A_step_that_changes_its_argument_is_shown_as_drawn()
    {
        var adds = Steps(() => new Dial()).Step("add", Lists(Integers().AtLeast(1).AtMost(1)).OfSize(2), (dial, by) =>
        {
            by[0] = 7;
            by[1] = 8;
            Assert.NotEqual(0, dial.At);
        });
        Assert.Contains("add([1, 1])", Assert.Throws<PropertyFailedException>(() => ForAll(adds).Check("Adds")).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_step_a_pass_takes_is_never_written()
    {
        ForAll(Steps(() => new Dial()).Step("look", Integers().Map(_ => new Told()), (_, _) => { })).Check("Looks");
        Assert.Equal(0, Told.Written);
        var sees = Steps(() => new Dial()).Step("see", Integers().Map(_ => new Told()), (_, _) => Assert.Fail("seen"));
        Assert.Throws<PropertyFailedException>(() => ForAll(sees).Check("Sees"));
        Assert.NotEqual(0, Told.Written);
    }

    /// <summary>A value that counts how often it's written.</summary>
    private sealed class Told
    {
        internal static int Written { get; private set; }

        public override string ToString()
        {
            Written++;
            return "told";
        }
    }
}
