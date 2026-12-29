using System;
using System.Collections.Generic;
using System.Linq;
using Proptastic.Choices;
using Proptastic.Report;

namespace Proptastic.Running;

/// <summary>How the search over every state checks that the other runs to a state go on as its shortest does, and shows two that don't.</summary>
internal sealed partial class StateSearch
{
    /// <summary>The other runs to compare, each state's first before any state's second.</summary>
    private List<Other> others = [];

    /// <summary>How many other runs there are, those there will never be runs to compare among them.</summary>
    private int everyOther;

    private int compared;

    /// <summary>The runs that compared.</summary>
    private int runs;

    /// <summary>How many of the other runs are kept to compare: for tests.</summary>
    internal int Kept => others.Count;

    /// <summary>Finds the other runs to a state: each state's first, then each state's second, and so on, as many as there could be runs for.</summary>
    private void FindOthers()
    {
        var counts = new int[order.Count];
        foreach (var other in EachOther())
        {
            counts[other.To]++;
            everyOther++;
        }
        var rounds = Rounds(counts);
        var seen = new int[order.Count];
        var found = new List<(int Nth, Other Other)>();
        foreach (var other in EachOther())
        {
            if (seen[other.To] < rounds)
            {
                found.Add((seen[other.To], other));
            }
            seen[other.To]++;
        }
        others = [.. found.OrderBy(nth => nth.Nth).ThenBy(nth => nth.Other.To).Select(nth => nth.Other)];
    }

    /// <summary>The fewest from each state that make as many as there are runs for, where each state has as many other runs as <paramref name="counts"/> says.</summary>
    private int Rounds(int[] counts)
    {
        var rounds = 0;
        for (var enough = 0; enough < Math.Min(Comparing, everyOther); rounds++)
        {
            enough += counts.Count(count => count > rounds);
        }
        return rounds;
    }

    /// <summary>Each way that isn't the first to where it leads. One 50 steps in can't be gone on from.</summary>
    private IEnumerable<Other> EachOther()
    {
        foreach (var first in order.Where(first => first.Steps + 1 < Stateful.Script<object>.Most))
        {
            for (var nth = 0; nth < graph.WaysFrom(first.State); nth++)
            {
                var way = new StateGraph.Way(first.State, nth);
                if (graph.Leads(way) is var to and not StateGraph.Nowhere && !IsFirst(graph.Placed(to), way))
                {
                    yield return new Other(graph.Placed(to), way);
                }
            }
        }
    }

    /// <summary>Whether the state at <paramref name="place"/> was first reached by <paramref name="way"/>.</summary>
    private bool IsFirst(int place, StateGraph.Way way) => place != 0 && order[place].By.Way == way;

    /// <summary>Goes on to the next of the other runs, where there is one and there are runs left.</summary>
    private void Compare()
    {
        if (compared == others.Count || runs >= Comparing)
        {
            at = null;
            return;
        }
        var (to, by) = others[compared];
        List<Leg> path = [.. PathTo(graph.Placed(by.State)), new Leg(by, graph.StepOf(by))];
        at = new ComparingOn(order[to].State, path, Along(path), ([], 0));
    }

    /// <summary>
    /// One way on from another run to a state, <paramref name="taken"/>, ended at
    /// <paramref name="to"/>: it must be the way the first run to that state went, and the last
    /// where that was. Their bounds may differ: a bound that matters gives one run a way the other
    /// hasn't.
    /// </summary>
    private void Alike(ComparingOn comparing, Choice[] taken, int? to)
    {
        runs++;
        var way = new StateGraph.Way(comparing.State, comparing.Taking.Way);
        var after = way with { Nth = way.Nth + 1 };
        var first = graph.Choices(graph.StepOf(way));
        var following = Exhaustive.Next(taken);
        if (graph.Leads(way) != (to ?? StateGraph.Nowhere) || !Values(first).SequenceEqual(Values(taken)))
        {
            Differ(way, first, new Differing(comparing.From, taken));
        }
        else if (graph.Taken(after) != following is not null)
        {
            var another = new Differing(comparing.From, following);
            Differ(following is null ? after : way, following is null ? graph.Choices(graph.StepOf(after)) : null, another);
        }
        else if (following is not null)
        {
            at = comparing.OnTo(following);
        }
        else
        {
            compared++;
            Compare();
        }
    }

    /// <summary>
    /// Goes on to run two runs to a state again, to be shown: the first to it goes on by its
    /// <paramref name="way"/>, with <paramref name="step"/> or without it, and
    /// <paramref name="another"/> differently.
    /// </summary>
    private void Differ(StateGraph.Way way, Choice[]? step, Differing another)
    {
        var shortest = Along(PathTo(graph.Placed(way.State)));
        var (sent, ways) = graph.Before(order.Select(first => first.State), way);
        var longer = Along([.. PathTo(graph.Placed(sent)), .. ways.Select(taken => new Leg(taken, graph.StepOf(taken)))]);
        // nothing the shortest run draws would say whether it has the step, where there's none
        at = step is null
            ? new Showing(way.State, (new Differing(longer, step), another), null)
            : new Showing(way.State, (new Differing(shortest, step), another), (longer, graph.Leads(way) is var to and not StateGraph.Nowhere ? to : null));
    }

    /// <summary>The run <paramref name="sent"/> didn't reach the state its ways led to: each is run to in turn, to find the first that leads elsewhere.</summary>
    private void Strayed(At sent)
    {
        CountedFor(sent);
        at = new Retracing(sent is ComparingOn comparing ? comparing.Path : PathTo(((Visiting)sent).Place), 1, sent);
    }

    /// <summary>Counts a run that took none of the ways it was <paramref name="sent"/> for.</summary>
    private void CountedFor(At sent)
    {
        if (sent is ComparingOn)
        {
            runs++;
        }
        else
        {
            graph.Ran();
        }
    }

    /// <summary>
    /// The first ways of a run being retraced ended at <paramref name="to"/>: where the last of them
    /// led elsewhere before, two runs to the state before it go on differently.
    /// </summary>
    private void Retraced(Retracing retracing, int? to)
    {
        CountedFor(retracing.Then);
        var last = retracing.Path[retracing.Ways - 1];
        if (graph.Leads(last.Way) != (to ?? StateGraph.Nowhere))
        {
            var step = graph.Choices(last.Step);
            Differ(last.Way, step, new Differing(Along(retracing.Path.GetRange(0, retracing.Ways - 1)), step));
        }
        else if (retracing.Ways < retracing.Path.Count)
        {
            at = retracing with { Ways = retracing.Ways + 1 };
        }
        else if (retracing.Then is Visiting visiting)
        {
            // each led where it did this time, so it's sent again
            GoOn(visiting.Place);
        }
        else
        {
            at = runs >= Comparing ? null : retracing.Then;
        }
    }

    /// <summary>One of the runs that show how two went on differently ended at <paramref name="to"/>.</summary>
    private void Showed(Showing showing, Choice[] drawn, int? to)
    {
        showing.Left.Dequeue();
        showing.Shown.Add(new Ran(to is null ? [] : places.Taken(), to));
        if (showing is { Longer: { } longer, Runs: var (one, another) } && showing.Strays(drawn))
        {
            at = new Showing(showing.State, (one with { From = longer.Run }, another), null);
        }
        else if (showing.Left.Count == 0)
        {
            throw Unlike(showing);
        }
    }

    /// <summary>Two runs to one state go on differently, each as it was shown.</summary>
    private Stopped Unlike(Showing showing)
    {
        var shown = new Queue<Ran>(showing.Shown);
        string Said(Differing run) => WentOn(shown.Dequeue().Taken, run.Step is null ? null : shown.Dequeue());
        return new Stopped(
            "two runs reach one state, then go on differently",
            [new Fact("state", places.Text(showing.State)), new Fact("one run", Said(showing.Runs.One)), new Fact("another", Said(showing.Runs.Another))],
            $"the next step depends on something {Word} leaves out: add it");
    }

    /// <summary>A run of the steps <paramref name="before"/>, then how one step more went: <c>put(1), then take() → 0</c>.</summary>
    private string WentOn(IReadOnlyList<string> before, Ran? after) =>
        (before.Count == 0 ? "no steps" : string.Join(", ", before)) + ", then " + How(before, after);

    private string How(IReadOnlyList<string> before, Ran? after) =>
        after is null ? "has no such step to take"
        : after.To is not { } place ? "a step whose draw is discarded"
        : after.Taken.Count == before.Count ? "skips that step"
        : after.Taken[^1] + " → " + places.Text(place);
}
