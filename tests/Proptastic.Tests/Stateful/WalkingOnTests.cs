using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Proptastic.Choices;
using Proptastic.Running;
using Proptastic.Stateful;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Stateful;

/// <summary>Runs of <c>.InEveryState(…)</c> that walk on find what runs from the start do (decision 225).</summary>
public partial class WalkingOnTests
{
    private const int Never = int.MaxValue;

    /// <summary>How a search ended: what a pass or a stop says, or what a run failed with; whether it passed; and its runs, each way a walk took counted as one.</summary>
    private sealed record Found(string Said, bool Passed, int Tries);

    /// <summary>A search of some steps' states, at most <paramref name="Most"/> runs to visit them, walking on after <paramref name="After"/> of those.</summary>
    private sealed record Limits(int After, int Most = Exhaustive.Most)
    {
        /// <summary>Whether a run may walk on, by how many came before it.</summary>
        internal Func<int, bool> May { get; init; } = _ => true;
    }

    /// <summary>What a run of a search drew, whether it was discarded, and what it failed with.</summary>
    private sealed record Made(Choice[] Drawn, bool Discarded, string Failure);

    /// <summary>A search and its runs, each made as a property's run makes it.</summary>
    private sealed class Searched<TState>(Steps<TState> steps, Func<TState, object?> state, Limits limits)
    {
        private readonly Places<TState> places = new(state, limits.Most) { WalksAfter = limits.After };

        private StateSearch? search;

        internal StateSearch Search => search ??= new StateSearch(places);

        /// <summary>How many runs were made.</summary>
        internal int Count { get; private set; }

        internal Made Make()
        {
            Search.Follow(limits.May(Count++));
            var source = Source.Stepwise(Search.Next());
            var watched = steps with { Watching = places.Watching(null) };
            var failure = "";
            try
            {
                Play.Of(watched, watched.AsItGoes ? new Script<TState>(source) : source.Draw(new StepsDomain<TState>(watched)));
            }
            catch (Rejection)
            {
                return new Made(source.Drew.Choices, true, "");
            }
            catch (Traced traced)
            {
                failure = traced.Message;
            }
            return new Made(source.Drew.Choices, false, failure);
        }

        /// <summary>Tells the search how the run <paramref name="made"/> went: how many ways it took that count besides it.</summary>
        internal int Told(Made made) => made.Failure.Length > 0 ? Search.Failed(made.Drawn) : Search.Went(made.Drawn, !made.Discarded);

        internal Found Find()
        {
            var tries = 0;
            try
            {
                while (!Search.Done)
                {
                    var breaking = Search.Breaking;
                    var made = Make();
                    var ways = breaking ? 0 : Told(made);
                    if (breaking || (made.Failure.Length > 0 && ways == 0))
                    {
                        return new Found($"{made.Failure} on {string.Join(" ", made.Drawn)}", false, tries);
                    }
                    tries += ways + (made.Discarded || made.Failure.Length > 0 ? 0 : 1);
                }
            }
            catch (StateSearch.Stopped stopped)
            {
                return new Found(stopped.Rendered("p", 100), false, tries);
            }
            return new Found(Search.Passed("p"), true, tries);
        }
    }

    private static Found Searching<TState>(Steps<TState> steps, Func<TState, object?> state, Limits limits) => new Searched<TState>(steps, state, limits).Find();

    /// <summary>A generated model's state: where it is, and how many steps it's taken, which its key hides.</summary>
    internal sealed class At
    {
        internal int Place { get; set; }

        internal int Steps { get; set; }
    }

    private const int Skips = -1;
    private const int Breaks = -2;
    private const int Throws = -3;

    /// <summary>Where each way leads from each of <paramref name="states"/> places, or what it does instead.</summary>
    private static int[][] Table(System.Random random, int states, int ways)
    {
        int Led(int from) => random.Next(24) is var pick && pick < 3 ? Skips : pick < 10 ? (from + 1) % states : random.Next(states);
        int[][] to = [.. Enumerable.Range(0, states).Select(from => (int[])[.. Enumerable.Range(0, ways).Select(_ => Led(from))])];
        for (var broken = random.Next(4); broken > 1; broken--)
        {
            to[random.Next(states)][random.Next(ways)] = random.Next(2) == 0 ? Breaks : Throws;
        }
        return to;
    }

    /// <summary>What a generated model's steps do: go as <paramref name="to"/> says, and after <paramref name="trips"/> steps, where not 0, back to 0.</summary>
    internal sealed class Model(int[][] to, int trips)
    {
        internal int States => to.Length;

        /// <summary>How many ways the first of its two steps has, of twice as many.</summary>
        internal int Ways => to[0].Length / 2;

        internal void Take(At at, int way)
        {
            var next = to[at.Place][way];
            Assume(next != Skips);
            if (next == Throws)
            {
                throw new InvalidOperationException("boom");
            }
            at.Steps++;
            at.Place = next >= 0 && trips > 0 && at.Steps % trips == 0 ? 0 : next;
        }

        /// <summary>Where a shown run was, <c>one(0), two(3), then one(2) → 7</c>, and where its last step led, or -1 where it took none.</summary>
        internal (int Before, int Led) Goes(string run)
        {
            var at = new At();
            var parts = run.Split(", then ");
            foreach (var step in parts[0] == "no steps" ? [] : parts[0].Split(", "))
            {
                Take(at, Way(step));
            }
            var before = at.Place;
            if (!parts[1].Contains(" → ", StringComparison.Ordinal))
            {
                return (before, -1);
            }
            Take(at, Way(parts[1]));
            return (before, at.Place);
        }

        private int Way(string step) => Number(step[4..step.IndexOf(')')]) + (step.StartsWith("one", StringComparison.Ordinal) ? 0 : Ways);
    }

    private static int Number(string text) => int.Parse(text, CultureInfo.InvariantCulture);

    /// <summary>The model <paramref name="seed"/> generates, and its steps: drawn ahead or from the state, some discarded, some not allowed; <paramref name="hidden"/> where its key leaves out what a step depends on.</summary>
    private static (Model Model, Steps<At> Steps) Generated(int seed, bool hidden)
    {
        var random = new System.Random(seed);
        var states = 1 + random.Next(40);
        var most = random.Next(6);
        var kind = random.Next(4);
        var gated = random.Next(states);
        var table = Table(random, states, (2 * most) + 2);
        var model = new Model(table, hidden ? 2 + random.Next(6) : 0);
        var ways = Integers().AtLeast(0).AtMost(most);
        var start = Steps(() => new At());
        var one = kind switch
        {
            1 => start.Step("one", ways.Map(way =>
            {
                Assume(way != 1);
                return way;
            }), model.Take),
            2 => start.Step("one", FromState((At at) => Integers().AtLeast(0).AtMost(at.Place % (most + 1))), model.Take),
            3 => start.Step("one", ways, model.Take).When(at => at.Place != gated),
            _ => start.Step("one", ways, model.Take),
        };
        return (model, one.Step("two", ways, (at, way) => model.Take(at, most + 1 + way)).Invariant("whole", at => at.Place >= 0));
    }

    private static Found Walked(int seed, bool hidden, int after, int most = Exhaustive.Most) =>
        Searching(Generated(seed, hidden).Steps, at => at.Place, new Limits(after, most));

    [Fact]
    public void Walking_ends_as_runs_from_the_start_do_on_generated_models()
    {
        for (var seed = 0; seed < 150; seed++)
        {
            var straight = Walked(seed, false, Never);
            foreach (var after in (int[])[0, 30])
            {
                var walked = Walked(seed, false, after);
                Assert.Equal((seed, straight.Said), (seed, walked.Said));
                Assert.True(!walked.Passed || walked.Tries == straight.Tries, $"model {seed}");
            }
        }
    }

    [Fact]
    public void Walking_never_passes_a_model_whose_hidden_state_runs_from_the_start_find()
    {
        var apart = 0;
        for (var seed = 0; seed < 150; seed++)
        {
            var straight = Walked(seed, true, Never);
            foreach (var after in (int[])[0, 30])
            {
                var walked = Walked(seed, true, after);
                Assert.False(walked.Passed && !straight.Passed, $"model {seed}");
                if (walked.Said.Contains("then go on differently", StringComparison.Ordinal))
                {
                    DoAsTheySay(walked.Said, seed);
                    apart++;
                }
            }
        }
        Assert.InRange(apart, 51, 300);
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    /// <summary>The two runs shown differ, and both do as they're said to on the model <paramref name="seed"/> makes.</summary>
    private static void DoAsTheySay(string said, int seed)
    {
        // each is on its key's line, or on those after it
        var parts = Spaces().Replace(said, " ").Split([" state: ", " one run: ", " another: ", " ! "], StringSplitOptions.None);
        Assert.NotEqual(parts[2], parts[3]);
        var model = Generated(seed, true).Model;
        foreach (var run in parts[2..4])
        {
            var led = run.Contains(" → ", StringComparison.Ordinal) ? Number(run[(run.IndexOf('→') + 2)..]) : -1;
            Assert.Equal((seed, run, (Number(parts[1]), led)), (seed, run, model.Goes(run)));
        }
    }

    /// <summary>As many runs as visiting takes, so as many compare: a property passes only where its search does.</summary>
    [Fact]
    public void A_property_ends_as_its_search_does_whatever_its_limit()
    {
        var apart = 0;
        for (var seed = 0; seed < 20; seed++)
        {
            for (var most = 1; most < 60; most++)
            {
                var searched = Walked(seed, true, Never, most);
                var property = ForAll(Generated(seed, true).Steps).InEveryState(at => at.Place).Limit(most);
                var failure = Failure(property);
                Assert.Equal((seed, most, searched.Passed), (seed, most, failure is null));
                if (searched.Said.Contains("then go on differently", StringComparison.Ordinal))
                {
                    Assert.Contains("then go on differently", failure, StringComparison.Ordinal);
                    apart++;
                }
            }
        }
        Assert.True(apart > 40, $"{apart}");
    }

    /// <summary>Visiting takes every run it may, and so does comparing: the runs that show the two apart come after.</summary>
    [Theory]
    [InlineData(478, 12)]
    [InlineData(728, 17)]
    [InlineData(816, 10)]
    [InlineData(979, 10)]
    public void A_search_that_finds_runs_apart_with_its_last_runs_still_shows_them(int seed, int most) =>
        Assert.Contains(
            "then go on differently",
            Failure(ForAll(Generated(seed, true).Steps).InEveryState(at => at.Place).Limit(most)),
            StringComparison.Ordinal);

    /// <summary>What <paramref name="property"/> fails with, or null where it passes, unprinted.</summary>
    private static string? Failure(StatefulProperty<At> property)
    {
        using (Printed.To(TextWriter.Null, TextWriter.Null))
        {
            return Xunit.Record.Exception(() => property.Check("p"))?.Message;
        }
    }

    private sealed class Dial
    {
        internal int At { get; set; }
    }

    /// <summary><paramref name="count"/> switches, each set on or off, as the bits of a number.</summary>
    private static Steps<Dial> Switches(int count) =>
        Steps(() => new Dial()).Step("set", Integers().AtLeast(0).AtMost(count - 1), Booleans(), (set, at, on) =>
            set.At = on ? set.At | 1 << at : set.At & ~(1 << at));

    [Fact]
    public void Walks_make_fewer_runs_and_once_one_has_every_run_is_followed()
    {
        static (int Tries, int Runs) Runs(Limits limits)
        {
            var searched = new Searched<Dial>(Switches(3), set => set.At, limits);
            return (searched.Find().Tries, searched.Count);
        }
        Assert.Equal((296, 296), Runs(new Limits(Never)));
        Assert.Equal((296, 256), Runs(new Limits(0)));
        Assert.Equal((296, 276), Runs(new Limits(20)));
        // from the first that may walk on, though none after may
        Assert.Equal((296, 296), Runs(new Limits(20) { May = run => run == 25 }));
    }

    /// <summary>60 states round, one way on from each, that fails at <paramref name="breaks"/>.</summary>
    private static Steps<Dial> Ring(int breaks) =>
        Steps(() => new Dial()).Step("on", ring =>
        {
            ring.At = (ring.At + 1) % 60;
            Assert.NotEqual(breaks, ring.At);
        });

    [Fact]
    public void A_walk_is_as_long_as_the_longest_run_from_the_start()
    {
        foreach (var breaks in (int[])[-1, 49, 50, 51])
        {
            Assert.Equal(Searching(Ring(breaks), ring => ring.At, new Limits(Never)).Said, Searching(Ring(breaks), ring => ring.At, new Limits(0)).Said);
        }
        // two of no steps, and the 48 a walk took before it failed on the next, which is then run to
        Assert.Equal(2 + 48, Searching(Ring(49), ring => ring.At, new Limits(0)).Tries);
    }

    [Fact]
    public void A_walk_that_the_limit_stops_says_what_it_found() =>
        Assert.Contains("states so far: 18\n   the furthest: 4 steps in", Searching(Switches(5), set => set.At, new Limits(0, 55)).Said, StringComparison.Ordinal);

    [Fact]
    public void Once_a_walk_failed_the_limit_ends_the_search_as_it_did()
    {
        var stopped = 0;
        for (var most = 1; most < 80; most++)
        {
            var failed = new bool[1];
            var adds = Steps(() => new Dial()).Step("add", Integers().AtLeast(0).AtMost(2), (dial, by) =>
            {
                dial.At = (dial.At + by) % 20;
                failed[0] |= dial.At == 13;
                if (dial.At == 13)
                {
                    throw new InvalidOperationException("unlucky");
                }
            });
            var said = Searching(adds, dial => dial.At, new Limits(0, most)).Said;
            Assert.Equal((most, failed[0]), (most, said.Contains("add(", StringComparison.Ordinal)));
            stopped += failed[0] ? 0 : 1;
        }
        Assert.InRange(stopped, 5, 60);
    }

    /// <summary>A ring of six states, two ways on from each to the next, whose <paramref name="odd"/>th step, of all the runs', stays where it is.</summary>
    private static Steps<Dial> Sticking(int odd)
    {
        var taken = new int[1];
        return Steps(() => new Dial()).Step("on", Booleans(), (ring, _) => ring.At = ++taken[0] == odd ? ring.At : (ring.At + 1) % 6);
    }

    /// <summary>How many of 149 end as with no stray, and the runs they took to find it did: with a limit for them all, with one that's soon reached, and with as many as visiting takes.</summary>
    [Theory]
    [InlineData(Exhaustive.Most, 123, 310)]
    [InlineData(20, 117, 268)]
    [InlineData(19, 99, 142)]
    [InlineData(14, 68, 0)]
    public void A_run_that_strays_once_is_sent_again(int most, int alike, int more)
    {
        var steady = Searching(Sticking(0), ring => ring.At, new Limits(3, most));
        var strayed = Enumerable.Range(1, 149).Select(odd => Searching(Sticking(odd), ring => ring.At, new Limits(3, most))).Where(found => found.Said == steady.Said).ToList();
        Assert.Equal((alike, more), (strayed.Count, strayed.Sum(found => found.Tries - steady.Tries)));
    }

    [Fact]
    public void Each_run_made_again_to_find_where_one_strayed_counts_to_its_own_limit()
    {
        // one that compares strays: the runs made again leave fewer to compare
        Assert.Contains("4 of 7 other runs to them compared", Searching(Sticking(14), ring => ring.At, new Limits(3, 14)).Said, StringComparison.Ordinal);
        // one that visits does: they leave fewer to visit
        Assert.Contains("15 runs didn't reach every state", Searching(Sticking(8), ring => ring.At, new Limits(3, 15)).Said, StringComparison.Ordinal);
        // and once they've all been made, it isn't sent again
        Assert.Equal(10, Searching(Sticking(8), ring => ring.At, new Limits(3, 10)).Tries);
    }

    /// <summary>
    /// Two places, gone round by up to 2, whose key leaves out the steps taken so far: they say the
    /// <paramref name="most"/> a step may go round by, and one that's <paramref name="discarded"/>;
    /// going by <paramref name="skipped"/> is skipped.
    /// </summary>
    private static Found Fickle(Func<int, int> most, Func<int, int> discarded, int skipped)
    {
        var steps = Steps(() => new At()).Step(
            "go",
            FromState((At at) => Integers().AtLeast(0).AtMost(most(at.Steps)).Map(by =>
            {
                Assume(by != discarded(at.Steps));
                return by;
            })),
            (at, by) =>
            {
                Assume(by != skipped);
                at.Steps++;
                at.Place = (at.Place + by) % 2;
            });
        return Searching(steps, at => at.Place, new Limits(0));
    }

    private const int None = 9;

    [Fact]
    public void A_run_shown_has_the_step_its_said_to_take_or_hasnt()
    {
        // after two steps, not at the start, it may go by 2
        var more = Fickle(taken => taken % 3 == 0 ? 1 : 2, _ => None, 0).Said;
        Assert.Contains("one run: no steps, then has no such step to take\n", more, StringComparison.Ordinal);
        Assert.Contains("another: go(1), go(1), then go(2) → 0\n", more, StringComparison.Ordinal);
        // from the start it may only go by 0, or by 1, which it skips
        var fewer = Fickle(taken => taken % 2 == 0 ? 1 : 2, _ => None, 1).Said;
        Assert.Contains("one run: go(0), then go(2) → 0\n", fewer, StringComparison.Ordinal);
        Assert.Contains("another: no steps, then has no such step to take\n", fewer, StringComparison.Ordinal);
    }

    [Fact]
    public void A_run_shown_whose_step_is_discarded_is_the_shortest()
    {
        var found = Fickle(taken => taken % 2 == 0 ? 2 : 0, taken => taken % 2, None);
        Assert.Contains("one run: no steps, then a step whose draw is discarded\n", found.Said, StringComparison.Ordinal);
        Assert.Contains("another: go(2), then go(0) → 0\n", found.Said, StringComparison.Ordinal);
        // the longer run that found it isn't run to be shown
        Assert.Equal(8, found.Tries);
    }

    [Fact]
    public void As_many_others_are_kept_as_there_are_runs_to_compare_whatever_the_limit()
    {
        var turns = Steps(() => new Dial()).Step("turn", Integers().AtLeast(0).AtMost(299), (dial, by) => dial.At = (dial.At + by) % 400);
        var searched = new Searched<Dial>(turns, dial => dial.At, new Limits(0, 200_000));
        Assert.Contains("334 of 119,601 other runs to them compared", searched.Find().Said, StringComparison.Ordinal);
        Assert.Equal(250 * 400, searched.Search.Kept);
    }

    /// <summary>Its budget spent, a search with walks' failures still to say makes the first of those runs last.</summary>
    [Fact]
    public void A_search_stopped_early_still_fails_as_a_walk_did()
    {
        var turns = Steps(() => new Dial()).Step("turn", Integers().AtLeast(0).AtMost(9), (dial, by) =>
            dial.At = dial.At is 5 or 6 && by == 0 ? throw new InvalidOperationException("sticks") : (dial.At + by) % 40);
        var searched = new Searched<Dial>(turns, dial => dial.At, new Limits(0));
        Assert.False(searched.Search.Breaks());
        var broke = new List<Choice[]>();
        while (broke.Count < 2)
        {
            var made = searched.Make();
            var ways = searched.Told(made);
            if (made.Failure.Length > 0)
            {
                Assert.NotEqual(0, ways);
                broke.Add(made.Drawn);
            }
        }
        Assert.False(searched.Search.Breaking);
        Assert.True(searched.Search.Breaks());
        Assert.True(searched.Search.Breaking);
        var again = searched.Make();
        Assert.EndsWith("threw: turn(0)", again.Failure, StringComparison.Ordinal);
        Assert.Equal(broke[0], again.Drawn);
        Assert.NotEqual(broke[1], again.Drawn);
    }
}
