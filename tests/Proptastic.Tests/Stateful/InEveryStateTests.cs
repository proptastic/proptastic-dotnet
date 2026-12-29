using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Proptastic.Running;
using Proptastic.Stateful;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Stateful;

/// <summary><c>.InEveryState(…)</c>: every state a small model reaches (decision 223).</summary>
public class InEveryStateTests
{
    private static string Kept => Settings.Said("PROPTASTIC_DIR")!;

    /// <summary>A state of one number and one flag.</summary>
    internal sealed class Cell
    {
        internal int Number { get; set; }

        internal bool Flag { get; set; }
    }

    /// <summary>Switches numbered from 0, each set on or off.</summary>
    private static Steps<Cell> Switches(int count) =>
        Steps(() => new Cell())
            .Step("set", Integers().AtLeast(0).AtMost(count - 1), Booleans(), (cell, at, on) =>
                cell.Number = on ? cell.Number | 1 << at : cell.Number & ~(1 << at));

    /// <summary>Every run a search of <paramref name="steps"/>, of at most <paramref name="most"/> runs, asks for, made.</summary>
    private static StateSearch Searched<TState>(Steps<TState> steps, Func<TState, object?> state, int most = Exhaustive.Most)
    {
        var places = new Places<TState>(state, most);
        var watched = steps with { Watching = places.Watching(steps.Watching) };
        var search = new StateSearch(places);
        while (!search.Done)
        {
            var source = Source.Stepwise(search.Next());
            var ended = true;
            try
            {
                Play.Of(watched, watched.AsItGoes ? new Script<TState>(source) : source.Draw(new StepsDomain<TState>(watched)));
            }
            catch (Rejection)
            {
                ended = false;
            }
            search.Went(source.Drew.Choices, ended);
        }
        return search;
    }

    /// <summary>What the search of <paramref name="steps"/> stops with, as the property <c>p</c> fails, 100 wide.</summary>
    private static string Stopped<TState>(Steps<TState> steps, Func<TState, object?> state, int most = Exhaustive.Most) =>
        Assert.Throws<StateSearch.Stopped>(() => Searched(steps, state, most)).Rendered("p", 100);

    [Fact]
    public void A_pass_says_how_many_states_it_visited_and_how_far_in()
    {
        Assert.Equal("p passed in every state: 8, the furthest 3 steps in", Searched(Switches(3), cell => cell.Number).Passed("p"));
        var still = Steps(() => new Cell()).Step("look", _ => { });
        Assert.Equal("p passed in every state: 1, the furthest 0 steps in", Searched(still, cell => cell.Number).Passed("p"));
    }

    [Fact]
    public void A_pass_prints_its_line_and_its_event_has_no_how_sure()
    {
        Assert.Equal("Switches passed in every state: 4, the furthest 2 steps in", PassPrinted(() => ForAll(Switches(2)).InEveryState(cell => cell.Number).Check("Switches")));
        var told = JsonNode.Parse(File.ReadAllText(Assert.Single(Directory.GetFiles(Path.Combine(Kept, "events")))))!;
        Assert.Equal("property-passed", (string)told["reason"]!);
        Assert.Null(told["howSure"]);
    }

    [Fact]
    public void The_first_failure_takes_the_fewest_steps_there_are()
    {
        var failure = Assert.Throws<PropertyFailedException>(() =>
            ForAll(Switches(4).Invariant("not all on", cell => cell.Number != 0b1111)).InEveryState(cell => cell.Number).Check("AllOn"));
        Assert.StartsWith("invariant \"not all on\" broke after step 4: set(", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_pass_draws_nothing_at_random_and_counts_its_runs()
    {
        var starts = 0;
        var flags = Steps(() =>
        {
            starts++;
            return new Cell();
        }).Step("set", Booleans(), (cell, on) => cell.Flag = on);
        ForAll(flags).Seed(1).InEveryState(cell => cell.Flag).Check("Counted");
        var once = starts;
        ForAll(flags).Seed(2).InEveryState(cell => cell.Flag).Check("Counted");
        // two runs of no steps; two ways on from each of two states; then two from each of the
        // three other runs that reached one; and the nondeterministic check runs ten again. Another
        // seed runs the same.
        Assert.Equal((2 + (2 * 2) + (3 * 2) + Determinism.Most, 2 * once), (once, starts));
    }

    [Fact]
    public void Omnistatewise_is_the_same()
    {
        var failure = Assert.Throws<PropertyFailedException>(() =>
            ForAll(Switches(2).Invariant("not both on", cell => cell.Number != 0b11)).Omnistatewise(cell => cell.Number).Check("Both"));
        Assert.StartsWith("invariant \"not both on\" broke after step 2: set(", failure.Message, StringComparison.Ordinal);
        Assert.Equal(
            PassPrinted(() => ForAll(Switches(3)).InEveryState(cell => cell.Number).Check("Same")),
            PassPrinted(() => ForAll(Switches(3)).Omnistatewise(cell => cell.Number).Check("Same")));
    }

    /// <summary>What <paramref name="check"/> printed, trimmed.</summary>
    private static string PassPrinted(Action check)
    {
        var said = new StringWriter();
        using (Printed.To(said, TextWriter.Null))
        {
            check();
        }
        return said.ToString().Trim();
    }

    [Fact]
    public void A_model_with_no_end_fails_and_says_how_far_it_got()
    {
        var adds = Steps(() => new Cell()).Step("add", Integers().AtLeast(0).AtMost(9), (cell, by) => cell.Number += by);
        Assert.Equal(
            """
            p failed: 200 runs didn't reach every state
              states so far: 28
               the furthest: 3 steps in
              ! bound what the steps draw or how far the state can go, leave out of .InEveryState(…) what no step depends on, allow more with .Limit(…), or take it off to sample runs
            """.ReplaceLineEndings("\n"),
            Stopped(adds, cell => cell.Number, 200));
        var slow = Steps(() => new Cell()).Step("add", cell => cell.Number++);
        Assert.StartsWith(
            "p failed: the 50 steps a run may take didn't reach every state\n  states so far: 51\n",
            Stopped(slow, cell => cell.Number),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Just_as_many_runs_as_it_may_make_is_enough()
    {
        const int runs = 2 + (4 * 4);
        Assert.True(Searched(Switches(2), cell => cell.Number, runs).Done);
        Assert.Contains("didn't reach every", Stopped(Switches(2), cell => cell.Number, runs - 1), StringComparison.Ordinal);
    }

    [Fact]
    public void A_state_that_leaves_out_what_the_next_step_depends_on_fails()
    {
        // the lamp blows on its third press, which its light doesn't show
        var lamp = Steps(() => new Cell()).Step("press", cell =>
        {
            cell.Number = Math.Min(3, cell.Number + 1);
            cell.Flag = !cell.Flag && cell.Number < 3;
        });
        Assert.Equal(
            """
            p failed: two runs reach one state, then go on differently
                state: false
              one run: no steps, then press() → true
              another: press(), press(), then press() → false
              ! the next step depends on something .InEveryState(…) leaves out: add it
            """.ReplaceLineEndings("\n"),
            Stopped(lamp, cell => cell.Flag));
    }

    [Fact]
    public void A_step_one_run_skips_or_hasnt_is_told_apart()
    {
        // opening shows nothing, and passing needs it
        var skips = Steps(() => new Cell())
            .Step("open", cell => cell.Flag = true)
            .Step("pass", cell => cell.Number = 1).When(cell => cell.Flag);
        var skipped = Stopped(skips, cell => cell.Number);
        Assert.Contains("  one run: no steps, then skips that step\n", skipped, StringComparison.Ordinal);
        Assert.Contains("  another: open(), then pass() → 1\n", skipped, StringComparison.Ordinal);
        var more = Picking(cell => cell.Flag ? 1 : 0);
        Assert.Contains("  one run: no steps, then has no such step to take\n", more, StringComparison.Ordinal);
        Assert.Contains("  another: open(), then pick(1) → 0\n", more, StringComparison.Ordinal);
        var fewer = Picking(cell => cell.Flag ? 0 : 1);
        Assert.Contains("  one run: no steps, then pick(1) → 0\n", fewer, StringComparison.Ordinal);
        Assert.Contains("  another: open(), then has no such step to take\n", fewer, StringComparison.Ordinal);
    }

    /// <summary>What a search stops with where opening, unseen, changes how far a pick may go, <paramref name="highest"/>.</summary>
    private static string Picking(Func<Cell, int> highest) =>
        Stopped(
            Steps(() => new Cell())
                .Step("open", cell => cell.Flag = true)
                .Step("pick", FromState((Cell cell) => Integers().AtLeast(0).AtMost(highest(cell))), (_, _) => { }),
            cell => cell.Number);

    [Fact]
    public void A_failure_only_another_run_to_a_state_reaches_is_found()
    {
        // a third put breaks it, though how many there were isn't in the state
        var puts = Steps(() => new Cell()).Step("put", cell => cell.Number++).Invariant("holds two", cell => cell.Number < 3);
        var failure = Assert.Throws<PropertyFailedException>(() => ForAll(puts).InEveryState(cell => cell.Number > 0).Check("Puts"));
        Assert.Contains("broke after step 3: put()", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_state_with_no_equals_fails_at_once()
    {
        var still = Steps(() => new Cell()).Step("look", _ => { });
        var stopped = Stopped(still, cell => cell);
        Assert.StartsWith("p failed: its state at the start isn't equal to itself\n  one run: ", stopped, StringComparison.Ordinal);
        Assert.EndsWith("as a value with Equals, such as a record, and start each run the same", stopped, StringComparison.Ordinal);
    }

    [Fact]
    public void A_state_may_be_null()
    {
        var once = Steps(() => new Cell()).Step("set", cell => cell.Flag = true);
        Assert.Equal("p passed in every state: 2, the furthest 1 step in", Searched(once, cell => cell.Flag ? "set" : null).Passed("p"));
        var lost = Steps(() => new Cell()).Step("add", cell => cell.Number++);
        Assert.Contains("    state: null\n", Stopped(lost, cell => cell.Number > 1 ? "two" : null), StringComparison.Ordinal);
    }

    [Fact]
    public void A_discarded_draw_is_a_way_that_goes_nowhere()
    {
        var odd = Steps(() => new Cell())
            .Step("set", Integers().AtLeast(0).AtMost(3).Map(number =>
            {
                Assume(number % 2 == 1);
                return number;
            }), (cell, number) => cell.Number = number);
        Assert.Equal("p passed in every state: 3, the furthest 1 step in", Searched(odd, cell => cell.Number).Passed("p"));
    }

    [Fact]
    public void The_other_runs_are_compared_up_to_a_limit()
    {
        // 8 states by 6 ways are 48 runs, 41 of them to a state seen before; 60 more compare ten
        Assert.Equal(
            "p passed in every state: 8, the furthest 3 steps in · 10 of 41 other runs to them compared",
            Searched(Switches(3), cell => cell.Number, 60).Passed("p"));
    }

    [Fact]
    public void A_budget_that_runs_out_says_how_many_states_it_visited()
    {
        Assert.Equal(
            "proptastic: p passed in 4 states so far, before its budget of 2s ran out",
            Searched(Switches(2), cell => cell.Number).RanOut("p", "2s"));
    }

    [Fact]
    public void A_search_makes_as_many_runs_as_its_given()
    {
        // two runs of no steps, and four ways on from each of four states
        ForAll(Switches(2)).InEveryState(cell => cell.Number).Limit(18).Check("Enough");
        var stopped = Assert.Throws<PropertyFailedException>(() => ForAll(Switches(2)).Limit(17).InEveryState(cell => cell.Number).Check("Short"));
        Assert.StartsWith("Short failed: 17 runs didn't reach every state", stopped.Message);
        Assert.Contains("allow more with .Limit(…)", stopped.Message);
    }

    [Theory]
    [InlineData(17, 34)]
    [InlineData(100_000, 200_000)]
    [InlineData(1_000_000, 1_100_000)]
    [InlineData(int.MaxValue, int.MaxValue + 100_000L)]
    public void The_most_runs_it_makes_are_those_that_visit_and_up_to_100000_that_compare(int most, long made) =>
        Assert.Equal(made, new StateSearch(new Places<Cell>(cell => cell.Number, most)).Limit);

    /// <summary>Ten times the limit is past an int, and a draw is discarded.</summary>
    [Theory]
    [InlineData(300_000_000)]
    [InlineData(int.MaxValue)]
    public void A_limit_of_as_many_runs_as_there_can_be_still_allows_a_discarded_draw(int most)
    {
        var even = Steps(() => new Cell()).Step("set", Integers().AtLeast(0).AtMost(3), (cell, number) =>
        {
            Assume(number % 2 == 0);
            cell.Number = number;
        });
        ForAll(even).InEveryState(cell => cell.Number).Limit(most).Check("Even");
    }

    [Fact]
    public void A_limit_needs_every_state_and_a_run()
    {
        const string alone = "proptastic: .Limit(…) is how many runs .InEveryState(…) may take to visit every state: add that, or say how many random runs to make with .Tries(…)";
        var limited = ForAll(Switches(2)).Limit(9);
        Assert.Equal(alone, Assert.Throws<ArgumentException>(() => limited.Check("Alone")).Message);
        Assert.Equal(alone, Assert.Throws<ArgumentException>(() => limited.Threads(2).Check("Threaded")).Message);
        var none = ForAll(Switches(2)).InEveryState(cell => cell.Number).Limit(0);
        Assert.Equal("proptastic: .Limit(n) takes at least 1 run: 0", Assert.Throws<ArgumentException>(() => none.Check("None")).Message);
    }

    [Fact]
    public void It_doesnt_go_with_threads()
    {
        var threaded = ForAll(Switches(2)).InEveryState(cell => cell.Number).Threads(2);
        var refused = Assert.Throws<ArgumentException>(() => threaded.Check("Threaded"));
        Assert.Equal("proptastic: .InEveryState(…) visits states one step at a time: take it off to run steps on threads", refused.Message);
    }

    [Fact]
    public void Examples_run_before_every_state()
    {
        var first = new List<string>();
        var logged = Steps(() => new Cell()).Step("set", Booleans(), (cell, on) =>
        {
            cell.Flag = on;
            first.Add($"set({on})");
        });
        ForAll(logged).Example(Step("set", true)).InEveryState(cell => cell.Flag).Check("Logged");
        Assert.Equal(["set(True)", "set(False)"], first.Take(2));
    }

    [Fact]
    public void A_budget_that_runs_out_passes_saying_how_many_states_it_visited()
    {
        var slow = Steps(() => new Cell()).Step("add", cell => cell.Number++);
        var error = new StringWriter();
        using (Settings.Within(new Dictionary<string, string> { ["PROPTASTIC_BUDGET"] = "1ms" }))
        using (Printed.To(TextWriter.Null, error))
        {
            ForAll(slow).InEveryState(cell => cell.Number).Check("Budgeted");
        }
        Assert.Matches("^proptastic: Budgeted passed in [0-9,]+ states? so far, before its budget of 1ms ran out$", error.ToString().Trim());
    }

    [Fact]
    public void Corpus_entries_run_before_every_state()
    {
        var first = new List<bool>();
        var logged = Steps(() => new Cell()).Step("set", Booleans(), (cell, on) => first.Add(cell.Flag = on));
        var stateful = ForAll(logged).InEveryState(cell => cell.Flag);
        stateful.Check("Entries");
        var folder = Directory.GetDirectories(Settings.Said("PROPTASTIC_CORPUS")!).Single();
        var domain = File.ReadAllLines(Path.Combine(folder, Proptastic.Files.Corpus.Description)).Single(line => line.StartsWith("domain=", StringComparison.Ordinal));
        Proptastic.Files.Corpus.Add(folder, Proptastic.Choices.ChoiceSequence.Parse("1/1 0/0 1/1 0/1"), "set(True)", domain["domain=".Length..]);
        first.Clear();
        // the entry isn't one of the search's runs: told to it, it would be taken as the start
        Assert.Equal("Entries passed in every state: 2, the furthest 1 step in", PassPrinted(() => stateful.Check("Entries")));
        Assert.Equal([true, false], first.Take(2));
    }

    /// <summary>A counter that adds 1 up to <paramref name="most"/>, and no further.</summary>
    private static Steps<Cell> Counter(int most = int.MaxValue) =>
        Steps(() => new Cell()).Step("add", cell => cell.Number = Math.Min(most, cell.Number + 1));

    [Fact]
    public void A_counter_that_stops_at_49_has_50_states_the_furthest_49_steps_in()
    {
        Assert.Equal("p passed in every state: 50, the furthest 49 steps in", Searched(Counter(49), cell => cell.Number).Passed("p"));
    }

    [Fact]
    public void One_that_goes_on_only_on_true_meets_the_50_steps()
    {
        var onTrue = Steps(() => new Cell()).Step("add", Booleans(), (cell, on) => cell.Number += on ? 1 : 0);
        Assert.StartsWith("p failed: the 50 steps a run may take didn't reach every state\n", Stopped(onTrue, cell => cell.Number), StringComparison.Ordinal);
    }

    [Fact]
    public void A_failure_in_the_50th_step_is_said_not_the_limit()
    {
        var failure = Assert.Throws<PropertyFailedException>(() =>
            ForAll(Counter().Invariant("under 50", cell => cell.Number < 50)).InEveryState(cell => cell.Number).Check("Fifty"));
        Assert.StartsWith("invariant \"under 50\" broke after step 50: add()", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_limit_of_10_runs_on_a_one_way_counter_sees_9_states()
    {
        Assert.Contains("  states so far: 9\n", Stopped(Counter(), cell => cell.Number, 10), StringComparison.Ordinal);
    }

    [Fact]
    public void A_budget_spent_on_the_last_run_didnt_run_out()
    {
        var starts = 0;
        var flags = Steps(() =>
        {
            // the search's twelfth run, its last, spends the budget
            if (++starts == 12)
            {
                System.Threading.Thread.Sleep(100);
            }
            return new Cell();
        }).Step("set", Booleans(), (cell, on) => cell.Flag = on);
        var error = new StringWriter();
        var said = new StringWriter();
        using (Settings.Within(new Dictionary<string, string> { ["PROPTASTIC_BUDGET"] = "50ms" }))
        using (Printed.To(said, error))
        {
            ForAll(flags).InEveryState(cell => cell.Flag).Check("Spent");
        }
        Assert.Equal("Spent passed in every state: 2, the furthest 1 step in", said.ToString().Trim());
        Assert.Equal("", error.ToString());
    }

    [Fact]
    public void A_second_check_whose_start_changed_starts_afresh()
    {
        var from = 0;
        var counted = ForAll(Steps(() => new Cell { Number = from }).Step("add", cell => cell.Number = Math.Min(from + 2, cell.Number + 1)))
            .InEveryState(cell => cell.Number);
        Assert.Equal("Again passed in every state: 3, the furthest 2 steps in", PassPrinted(() => counted.Check("Again")));
        from = 10;
        Assert.Equal("Again passed in every state: 3, the furthest 2 steps in", PassPrinted(() => counted.Check("Again")));
    }

    [Fact]
    public void Two_steps_of_different_values_that_end_alike_are_told_apart()
    {
        // opening, unseen, makes a pick draw twice where it drew once: one way on either way, to
        // the same state, by other choices
        var picks = Steps(() => new Cell())
            .Step("open", cell => cell.Flag = true)
            .Step("pick", FromState((Cell cell) => cell.Flag
                ? Domain(Integers().AtLeast(0).AtMost(0), Integers().AtLeast(0).AtMost(0), (one, two) => one + two)
                : Integers().AtLeast(0).AtMost(0)), (_, _) => { });
        Assert.Contains("two runs reach one state, then go on differently", Stopped(picks, cell => cell.Number), StringComparison.Ordinal);
    }

    /// <summary>The guides' desk: a reservation held while an order is out, a fill as late as two ticks.</summary>
    internal sealed class Desk(bool waits)
    {
        internal int Position { get; private set; } = 70;

        internal int Closed { get; private set; }

        internal SortedDictionary<string, int> Leases { get; } = new(StringComparer.Ordinal);

        internal SortedDictionary<string, int> Out { get; } = new(StringComparer.Ordinal);

        internal void Reserve(string order)
        {
            if (Closed == 0 && !Out.ContainsKey(order) && Position + (15 * Leases.Count) + 15 <= 100)
            {
                Leases[order] = 3;
                Out[order] = 2;
            }
        }

        internal void Execute(string order)
        {
            if (Out.Remove(order))
            {
                Leases.Remove(order);
                Position += 15;
            }
        }

        internal void Tick()
        {
            Closed = Math.Max(0, Closed - 1);
            foreach (var ticking in (SortedDictionary<string, int>[])[Leases, Out])
            {
                foreach (var order in ticking.Keys.ToList())
                {
                    ticking[order]--;
                    if (ticking[order] == 0)
                    {
                        ticking.Remove(order);
                    }
                }
            }
        }

        internal void Reopen()
        {
            Leases.Clear();
            Closed = waits ? 3 : 0;
        }

        /// <summary>All the next step depends on.</summary>
        internal (int, string, string, int) Whole() => (Position, Said(Leases), Said(Out), Closed);

        private static string Said(SortedDictionary<string, int> held) => string.Join(",", held.Select(pair => $"{pair.Key}={pair.Value}"));
    }

    private static Steps<Desk> TheDesk(bool waits)
    {
        var orders = Elements("A", "B", "C");
        return Steps(() => new Desk(waits))
            .Step("reserve", orders, (desk, order) => desk.Reserve(order))
            .Step("execute", orders, (desk, order) => desk.Execute(order))
            .Step("tick", desk => desk.Tick())
            .Step("reopen", desk => desk.Reopen())
            .Invariant("within the limit", desk => desk.Position <= 100);
    }

    [Fact]
    public void The_desk_keeps_its_limit_in_every_state_and_its_reopening_bug_is_found()
    {
        Assert.Equal("p passed in every state: 90, the furthest 7 steps in", Searched(TheDesk(true), desk => desk.Whole()).Passed("p"));
        var failure = Assert.Throws<PropertyFailedException>(() => ForAll(TheDesk(false)).InEveryState(desk => desk.Whole()).Check("Reopens"));
        Assert.StartsWith("invariant \"within the limit\" broke after step 7: execute(", failure.Message, StringComparison.Ordinal);
        var without = Stopped(TheDesk(true), desk => (desk.Position, string.Join(",", desk.Leases.Keys), desk.Closed));
        Assert.Contains("two runs reach one state, then go on differently", without, StringComparison.Ordinal);
    }

    [Fact]
    public void A_list_has_no_equals_of_its_own_so_fails_at_once()
    {
        var still = Steps(() => new Cell()).Step("look", _ => { });
        Assert.Contains("isn't equal to itself", Stopped(still, cell => ImmutableList.Create(cell.Number)), StringComparison.Ordinal);
    }
}
