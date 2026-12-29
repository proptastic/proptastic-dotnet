using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Proptastic.Choices;
using Proptastic.Report;

namespace Proptastic.Running;

/// <summary>
/// Where the runs of a stateful test's steps end, told apart by what <c>.InEveryState(…)</c> gives
/// of each state (decision 223). A state's place is its number in the order they came, from 0.
/// </summary>
internal interface IPlaces
{
    /// <summary>The place of the state the last run ended at, a new one for a state not seen before; null where it didn't end, as one whose draw was discarded.</summary>
    int? Place();

    /// <summary>The most runs a search may take to visit them.</summary>
    int Most { get; }

    /// <summary>The state at <paramref name="place"/>, as a failure shows it.</summary>
    string Text(int place);

    /// <summary>The steps the last run took, as a failure shows them.</summary>
    IReadOnlyList<string> Taken();
}

/// <summary>
/// Every state a small stateful model reaches, for <c>.InEveryState(…)</c> (decision 223): from each
/// state's first run, every way to take one step more, breadth first, each run taken from the start,
/// in the order <c>.Exhaustively()</c> runs a draw's values. A run that ends in a state not seen
/// before is that state's first. States are told apart by what the test's function gives, so once
/// they've all been visited, each other run that reached a state goes one step on too, each state's
/// first other run before any state's second: it must go on as the first did, or what the function
/// gives leaves something out. It makes at most <see cref="IPlaces.Most"/> runs to visit the states,
/// then as many to compare, up to 100,000: the other runs grow far faster than the states, so a
/// search given more to visit would spend far longer comparing.
/// </summary>
internal sealed partial class StateSearch(IPlaces places)
{
    /// <summary>The most runs it makes to visit the states.</summary>
    private readonly int most = places.Most;

    /// <summary>What every edition calls the word, as its hints name it.</summary>
    private const string Word = ".InEveryState(…)";

    private readonly List<State> states = [new(Reaching.Start)];

    /// <summary>The other runs to compare, each state's first before any state's second.</summary>
    private List<Other> others = [];

    private int compared;
    private int runs;
    private At? at = new Starting(false);

    /// <summary>The most runs it makes: those that visit the states, then those that compare.</summary>
    internal long Limit => (long)most + Comparing;

    private int Comparing => Math.Min(most, Exhaustive.Most);

    /// <summary>Whether there's nothing left to run.</summary>
    internal bool Done => at is null;

    /// <summary>The next run's choices, while there is one.</summary>
    internal Choice[] Next() => at?.Next() ?? throw new InvalidOperationException("the search over every state is done");

    /// <summary>
    /// The run of <paramref name="drawn"/> didn't fail, and <paramref name="ended"/>, or its draw
    /// was discarded: chooses the next. It throws <see cref="Stopped"/> where the search can't say
    /// it visited every state.
    /// </summary>
    internal void Went(Choice[] drawn, bool ended)
    {
        runs++;
        var place = places.Place();
        var to = ended ? place : null;
        switch (at)
        {
            case Starting starting:
                Started(starting, to);
                break;
            case Onward { Comparing: true } comparing:
                Alike(comparing, drawn, to);
                break;
            case Onward visiting:
                Visited(visiting, drawn, to);
                break;
            case Showing showing:
                Showed(showing, to);
                break;
        }
    }

    /// <summary><c>Keeps_its_limit passed in every state: 90, the furthest 7 steps in</c>, and, where the runs for it ran out, how many of the other runs to a state were compared.</summary>
    internal string Passed(string test) =>
        $"{test} passed in every state: {Grouped(states.Count)}, the furthest {Furthest()} in"
        + (compared < others.Count ? $" · {Grouped(compared)} of {Grouped(others.Count)} other runs to them compared" : "");

    /// <summary><c>proptastic: Keeps_its_limit passed in 4 states so far, before its budget of 2s ran out</c>: what a pass whose budget ran out first says it visited.</summary>
    internal string RanOut(string test, string budget) =>
        $"proptastic: {test} passed in {Grouped(states.Count)} {(states.Count == 1 ? "state" : "states")} so far, before its budget of {budget} ran out";

    /// <summary>The run of no steps, taken twice: both must end in one state.</summary>
    private void Started(Starting starting, int? to)
    {
        if (to == 1)
        {
            throw new Stopped(
                "its state at the start isn't equal to itself",
                [new Fact("one run", Text(0)), new Fact("another", Text(1))],
                $"a run of no steps must always end in one state: give {Word} what the next step depends on, as a value with Equals, such as a record, and start each run the same");
        }
        if (starting.Again)
        {
            Visit(0);
        }
        else
        {
            at = new Starting(true);
        }
    }

    /// <summary>Goes on from the state at <paramref name="place"/>, or, once there's none, to compare the other runs.</summary>
    private void Visit(int place)
    {
        if (place == states.Count)
        {
            others = ToCompare();
            runs = 0;
            Compare();
            return;
        }
        var first = states[place].First;
        if (first.Steps == Stateful.Script<object>.Most)
        {
            throw TooMany($"the {Stateful.Script<object>.Most} steps a run may take", "");
        }
        Enough();
        at = Onward.Visiting(place, first);
    }

    /// <summary>Refuses to go on once its runs are spent.</summary>
    private void Enough()
    {
        if (runs >= most)
        {
            throw TooMany($"{Grouped(most)} runs", "allow more with .Limit(…), ");
        }
    }

    /// <summary>It ran out of <paramref name="limit"/>; <paramref name="more"/> says how to allow more of it, where that can be.</summary>
    private Stopped TooMany(string limit, string more) => new(
        limit + " didn't reach every state",
        [new Fact("states so far", Grouped(states.Count)), new Fact("the furthest", Furthest() + " in")],
        $"bound what the steps draw or how far the state can go, leave out of {Word} what no step depends on, {more}or take it off to sample runs");

    /// <summary>One way on from a state's first run ended at <paramref name="to"/>.</summary>
    private void Visited(Onward onward, Choice[] drawn, int? to)
    {
        var taken = onward.Took(drawn, to is not null);
        var ways = states[onward.Place].Ways;
        var via = new Via(onward.Place, ways.Count);
        ways.Add(new Way(onward.Step(taken), to));
        if (to is { } place)
        {
            Reached(place, via, new Reaching(taken, onward.From.Steps + 1));
        }
        if (Exhaustive.Next(onward.Step(taken)) is not { } following)
        {
            Visit(onward.Place + 1);
            return;
        }
        Enough();
        at = onward.OnTo(following);
    }

    /// <summary><paramref name="run"/>, which came by <paramref name="via"/>, ended at <paramref name="place"/>: the first to, or another.</summary>
    private void Reached(int place, Via via, Reaching run)
    {
        if (place == states.Count)
        {
            states.Add(new State(run));
        }
        else if (run.Steps < Stateful.Script<object>.Most)
        {
            states[place].Others.Add(via);
        }
    }

    /// <summary>Every state's first other run, then every state's second, and so on.</summary>
    private List<Other> ToCompare() =>
        [.. states.SelectMany((state, place) => state.Others.Select((_, which) => new Other(place, which))).OrderBy(other => other.Which)];

    /// <summary>Goes on to the next of the other runs, where there is one and there are runs left.</summary>
    private void Compare()
    {
        if (compared == others.Count || runs >= Comparing)
        {
            at = null;
            return;
        }
        var other = others[compared];
        var via = states[other.Place].Others[other.Which];
        at = Onward.ToCompare(other.Place, states[via.Place].On(via.Way));
    }

    /// <summary>
    /// One way on from another run to a state ended at <paramref name="to"/>: it must be the way
    /// the first run to that state went, and the last where that was.
    /// </summary>
    private void Alike(Onward onward, Choice[] drawn, int? to)
    {
        var taken = onward.Took(drawn, to is not null);
        var state = states[onward.Place];
        var way = new Way(onward.Step(taken), to);
        var first = state.Ways[onward.Way];
        var following = Exhaustive.Next(way.Step);
        var after = onward.Way + 1 < state.Ways.Count ? state.Ways[onward.Way + 1].Step : null;
        if (!first.GoesAs(way))
        {
            at = Showing.Of(onward.Place, new Differing(state.First, first.Step), new Differing(onward.From, way.Step));
        }
        else if (after is null != following is null)
        {
            at = Showing.Of(onward.Place, new Differing(state.First, after), new Differing(onward.From, following));
        }
        else if (following is not null)
        {
            at = onward.OnTo(following);
        }
        else
        {
            compared++;
            Compare();
        }
    }

    /// <summary>One of the runs that show how two went on differently ended at <paramref name="to"/>.</summary>
    private void Showed(Showing showing, int? to)
    {
        showing.Left.Dequeue();
        showing.Shown.Add(new Ran(to is null ? [] : places.Taken(), to));
        if (showing.Left.Count > 0)
        {
            return;
        }
        var shown = new Queue<Ran>(showing.Shown);
        var said = showing.Runs.Select(run => WentOn(shown.Dequeue().Taken, run.Step is null ? null : shown.Dequeue())).ToList();
        throw new Stopped(
            "two runs reach one state, then go on differently",
            [new Fact("state", Text(showing.Place)), new Fact("one run", said[0]), new Fact("another", said[1])],
            $"the next step depends on something {Word} leaves out: add it");
    }

    /// <summary>A run of the steps <paramref name="before"/>, then how one step more went: <c>put(1), then take() → 0</c>.</summary>
    private string WentOn(IReadOnlyList<string> before, Ran? after) =>
        (before.Count == 0 ? "no steps" : string.Join(", ", before)) + ", then " + How(before, after);

    private string How(IReadOnlyList<string> before, Ran? after) =>
        after is null ? "has no such step to take"
        : after.To is not { } place ? "a step whose draw is discarded"
        : after.Taken.Count == before.Count ? "skips that step"
        : after.Taken[^1] + " → " + Text(place);

    private string Text(int place) => places.Text(place);

    /// <summary>How many steps the furthest state is from the start: <c>7 steps</c>.</summary>
    private string Furthest()
    {
        var furthest = states[^1].First.Steps;
        return $"{Grouped(furthest)} {(furthest == 1 ? "step" : "steps")}";
    }

    private static string Grouped(int count) => count.ToString("N0", CultureInfo.InvariantCulture);
}
