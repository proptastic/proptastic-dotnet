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

    /// <summary>What the runs have found, which a run that's followed adds to.</summary>
    StateGraph Graph { get; }

    /// <summary>After how many runs they may each take several ways on.</summary>
    int WalksAfter { get; }

    /// <summary>The state at <paramref name="place"/>, as a failure shows it.</summary>
    string Text(int place);

    /// <summary>The steps the last run took, as a failure shows them.</summary>
    IReadOnlyList<string> Taken();
}

/// <summary>
/// Every state a small stateful model reaches, for <c>.InEveryState(…)</c> (decision 223): from each
/// state's shortest run, every way to take one step more, breadth first, each run taken from the
/// start, in the order <c>.Exhaustively()</c> runs a draw's values. A run that ends in a state not
/// seen before is that state's shortest. States are told apart by what the test's function gives, so
/// once they've all been visited, each other run that reached a state goes one step on too, each
/// state's first other run before any state's second: it must go on as the first did, or what the
/// function gives leaves something out. It makes at most <see cref="IPlaces.Most"/> runs to visit
/// the states, then as many to compare, up to 100,000: the other runs grow far faster than the
/// states, so a search given more to visit would spend far longer comparing.
/// <para>
/// Past 100,000 runs, a run walks on: having taken the way it was sent to take, it takes the next
/// one not yet taken from wherever that led, and so on, so a way costs about a step, not a run from
/// the start (decision 225). What's visited, in which order, is the same: a state's shortest run is
/// still the first way to it, breadth first, and a failure on a walk is left for the shortest run
/// to meet.
/// </para>
/// </summary>
internal sealed partial class StateSearch(IPlaces places)
{
    /// <summary>What every edition calls the word, as its hints name it.</summary>
    private const string Word = ".InEveryState(…)";

    /// <summary>The most runs it makes to visit the states.</summary>
    private readonly int most = places.Most;

    private readonly StateGraph graph = places.Graph;

    /// <summary>The states in the order the fewest steps reach them.</summary>
    private readonly List<First> order = [new(0, 0, default, 0)];

    /// <summary>The shortest run to the state being gone on from.</summary>
    private Reaching from = Reaching.Start;

    /// <summary>Whether a run has been followed, as each is from then on.</summary>
    private bool followed;

    /// <summary>The first run that failed on a walk past the way it was sent to take, which the shortest run to it may not fail on.</summary>
    private Choice[]? broke;

    private At? at = new Starting(false);

    /// <summary>The most runs it makes: those that visit the states, then those that compare.</summary>
    internal long Limit => (long)most + Comparing;

    private int Comparing => Math.Min(most, Exhaustive.Most);

    /// <summary>Whether there's nothing left to run.</summary>
    internal bool Done => at is null;

    /// <summary>
    /// Whether the next run is one that failed on a walk, and no shorter run did: made again, it's
    /// how the property ends, as it did fail, whether or not it does now.
    /// </summary>
    internal bool Breaking => at is BreakingAgain;

    /// <summary>What the next run is for, while there is one.</summary>
    private At Now => at ?? throw new InvalidOperationException("the search over every state is done");

    /// <summary>The next run's choices, while there is one.</summary>
    internal Choice[] Next() => Now.Next(this);

    /// <summary>
    /// Follows the next run where it needs to be: once it may walk on, <paramref name="may"/>
    /// saying nothing else needs each run to take one way, and from then on, as a state's shortest
    /// run is then put together from others' steps.
    /// </summary>
    internal void Follow(bool may)
    {
        var walks = may && graph.Runs >= places.WalksAfter;
        if (at is Visiting visiting && (walks || followed))
        {
            graph.Follow(order[visiting.Place].State, from.Steps, walks);
            followed = true;
        }
        else if (at is ComparingOn comparing && followed)
        {
            graph.Follow(comparing.State, comparing.From.Steps, false);
        }
    }

    /// <summary>
    /// The run of <paramref name="drawn"/> didn't fail, and <paramref name="ended"/>, or was
    /// discarded: chooses the next. How many ways past its first it took, each a run of its own to
    /// count. It throws <see cref="Stopped"/> where the search can't say it visited every state.
    /// </summary>
    internal int Went(Choice[] drawn, bool ended)
    {
        var ran = Now;
        var to = ended ? places.Place() : null;
        var walked = graph.Ended(drawn);
        if (walked is { Arrived: false })
        {
            Strayed(ran);
            return 0;
        }
        if (ran is not Visiting visiting || walked is not { Ways: > 0 and var ways })
        {
            ran.Went(this, drawn, to);
            return 0;
        }
        GoOn(visiting.Place);
        return ways - 1;
    }

    /// <summary>
    /// The run of <paramref name="drawn"/> failed: how many ways it took first, where it was past
    /// the way it was sent to take, so the failure is left for a shorter run to meet; 0 where it's
    /// how the property ends.
    /// </summary>
    internal int Failed(Choice[] drawn)
    {
        var ways = graph.Failed();
        if (ways > 0 && at is Visiting visiting)
        {
            broke ??= drawn;
            GoOn(visiting.Place);
        }
        return ways;
    }

    /// <summary>Ends the search before it's done, its budget spent: whether a walk failed, so that run is still to be made again.</summary>
    internal bool Breaks()
    {
        if (broke is null)
        {
            return false;
        }
        at = new BreakingAgain(broke);
        return true;
    }

    /// <summary><c>Keeps_its_limit passed in every state: 90, the furthest 7 steps in</c>, and, where the runs for it ran out, how many of the other runs to a state were compared.</summary>
    internal string Passed(string test) =>
        $"{test} passed in every state: {Grouped(order.Count)}, the furthest {Furthest()} in"
        + (compared < everyOther ? $" · {Grouped(compared)} of {Grouped(everyOther)} other runs to them compared" : "");

    /// <summary><c>proptastic: Keeps_its_limit passed in 4 states so far, before its budget of 2s ran out</c>: what a pass whose budget ran out first says it visited.</summary>
    internal string RanOut(string test, string budget) =>
        $"proptastic: {test} passed in {Grouped(order.Count)} {(order.Count == 1 ? "state" : "states")} so far, before its budget of {budget} ran out";

    /// <summary>The run of no steps, taken twice: both must end in one state.</summary>
    private void Started(Starting starting, int? to)
    {
        graph.Ran();
        if (to == 1)
        {
            throw new Stopped(
                "its state at the start isn't equal to itself",
                [new Fact("one run", places.Text(0)), new Fact("another", places.Text(1))],
                $"a run of no steps must always end in one state: give {Word} what the next step depends on, as a value with Equals, such as a record, and start each run the same");
        }
        if (starting.Again)
        {
            GoOn(0);
        }
        else
        {
            at = new Starting(true);
        }
    }

    /// <summary>Goes on from the state at <paramref name="place"/> in the order while it has ways left to take, then from the next that has, or, once there's none, to compare the other runs.</summary>
    private void GoOn(int place)
    {
        while (graph.Asks(order[place].State) is null)
        {
            PlaceFrom(place);
            place++;
            if (place == order.Count)
            {
                VisitedAll();
                return;
            }
            if (order[place].Steps == Stateful.Script<object>.Most)
            {
                TooMany(place, $"the {Stateful.Script<object>.Most} steps a run may take", "");
                return;
            }
            from = Along(PathTo(place));
        }
        if (graph.Spent)
        {
            TooMany(place, $"{Grouped(most)} runs", "allow more with .Limit(…), ");
            return;
        }
        at = new Visiting(place);
    }

    /// <summary>Compares the other runs, every state visited, unless a walk failed, as that's how it ends.</summary>
    private void VisitedAll()
    {
        if (!Breaks())
        {
            FindOthers();
            Compare();
        }
    }

    /// <summary>Puts each state first reached from the state at <paramref name="place"/> next in the order.</summary>
    private void PlaceFrom(int place)
    {
        var (state, _, _, before) = order[place];
        var steps = graph.StepsFrom(state);
        for (var nth = 0; nth < graph.WaysFrom(state); nth++)
        {
            var way = new StateGraph.Way(state, nth);
            var to = graph.Leads(way);
            if (to != StateGraph.Nowhere && graph.Placed(to) < 0)
            {
                graph.Place(to, order.Count);
                order.Add(new First(to, place, new Leg(way, steps[nth]), before + 1));
            }
        }
    }

    /// <summary>The ways the shortest run to the state at <paramref name="place"/> takes.</summary>
    private List<Leg> PathTo(int place)
    {
        var path = new List<Leg>();
        for (var reached = place; reached != 0; reached = order[reached].Before)
        {
            path.Add(order[reached].By);
        }
        path.Reverse();
        return path;
    }

    /// <summary>The run that takes the ways of <paramref name="path"/>.</summary>
    private Reaching Along(IReadOnlyCollection<Leg> path) =>
        new([.. path.SelectMany(leg => (IEnumerable<Choice>)[Another, .. graph.Choices(leg.Step)])], path.Count);

    /// <summary>
    /// It ran out of <paramref name="limit"/> going on from the state at <paramref name="place"/>,
    /// unless a walk failed, as that's how it ends then: what it found, each state as few steps in
    /// as the ways taken so far reach it. <paramref name="more"/> says how to allow more of it,
    /// where that can be.
    /// </summary>
    private void TooMany(int place, string limit, string more)
    {
        if (Breaks())
        {
            return;
        }
        for (var next = place; next < order.Count; next++)
        {
            PlaceFrom(next);
        }
        throw new Stopped(
            limit + " didn't reach every state",
            [new Fact("states so far", Grouped(order.Count)), new Fact("the furthest", Furthest() + " in")],
            $"bound what the steps draw or how far the state can go, leave out of {Word} what no step depends on, {more}or take it off to sample runs");
    }

    /// <summary>How many steps the furthest state is from the start: <c>7 steps</c>.</summary>
    private string Furthest()
    {
        var furthest = order[^1].Steps;
        return $"{Grouped(furthest)} {(furthest == 1 ? "step" : "steps")}";
    }

    private static string Grouped(int count) => count.ToString("N0", CultureInfo.InvariantCulture);
}
