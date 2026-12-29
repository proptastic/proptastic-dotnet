using System;
using System.Linq;
using Proptastic.Choices;
using Proptastic.Running;
using Proptastic.Stateful;
using Xunit;
using Way = Proptastic.Running.StateGraph.Way;

namespace Proptastic.Tests.Stateful;

/// <summary>What a search over every state keeps of what its runs found, and how it follows one.</summary>
public class StateGraphTests
{
    /// <summary>A step of one choice in 0 to 2.</summary>
    private static Choice[] Step(ulong value) => [new Choice(value, 2)];

    /// <summary>A run at the state <paramref name="At"/> after a step.</summary>
    private sealed record Standing(int At, bool Marked = false) : IStanding
    {
        public int Ending() => At;

        public int Passing() => At;
    }

    /// <summary>A step drew <paramref name="value"/>, and led to <paramref name="to"/>: whether the run goes on.</summary>
    private static bool On(StateGraph graph, ulong value, int to, bool marked = false)
    {
        var source = Source.Replay(Step(value));
        source.Choice(2);
        return graph.Stepped(source, 0, new Standing(to, marked)) is not null;
    }

    private static StateGraph Following(int most)
    {
        var graph = new StateGraph(most);
        graph.Follow(0, 0, true);
        return graph;
    }

    [Fact]
    public void A_walk_goes_on_until_it_marks_a_label_or_the_runs_are_spent()
    {
        Assert.True(On(Following(9), 0, 1));
        Assert.False(On(Following(9), 0, 1, marked: true));
        Assert.False(On(Following(1), 0, 1));
    }

    [Fact]
    public void A_walk_takes_as_many_steps_as_a_run_may()
    {
        var graph = Following(99);
        for (var step = 1; step < Script<object>.Most; step++)
        {
            Assert.True(On(graph, 0, step));
        }
        Assert.False(On(graph, 0, Script<object>.Most));
    }

    [Fact]
    public void A_walk_goes_on_for_a_second()
    {
        Assert.False(StateGraph.TookLong(TimeSpan.FromSeconds(1)));
        Assert.True(StateGraph.TookLong(TimeSpan.FromSeconds(1) + new TimeSpan(1)));
    }

    /// <summary>A run is sent to state 1, <paramref name="lead"/> steps in, and is at each state of <paramref name="passing"/> in turn: it arrives only where its lead ends there.</summary>
    [Theory]
    [InlineData(true, 2, new[] { 0, 1 })]
    [InlineData(false, 2, new[] { 1, 0 })]
    [InlineData(false, 2, new[] { 1 })]
    [InlineData(false, 2, new int[0])]
    public void A_run_arrives_where_its_lead_ends_at_the_state_it_was_sent_to(bool arrives, int lead, int[] passing)
    {
        var graph = new StateGraph(9);
        graph.Took(0, Step(0), 1);
        graph.Follow(1, lead, true);
        foreach (var state in passing)
        {
            On(graph, 0, state);
        }
        Assert.Equal(arrives, graph.Ended([])!.Arrived);
    }

    [Fact]
    public void A_discarded_draw_is_a_way_that_goes_nowhere_where_the_run_had_arrived()
    {
        var graph = Following(9);
        On(graph, 0, 1);
        Choice[] drawn = [new(0, 2), new(1, 1), new(2, 2)];
        Assert.Equal(new StateGraph.Walked(true, 2), graph.Ended(drawn));
        Assert.Equal(StateGraph.Nowhere, graph.Leads(new Way(1, 0)));
        Assert.Equal(Step(2), graph.Choices(graph.StepOf(new Way(1, 0))));
        // on its way there, or told to stop, it took none
        graph.Follow(1, 2, true);
        On(graph, 0, 0);
        Assert.Equal(new StateGraph.Walked(false, 0), graph.Ended(drawn));
        graph.Follow(1, 0, false);
        Assert.Equal(new StateGraph.Walked(true, 0), graph.Ended(drawn));
        Assert.Null(graph.Ended(drawn));
        Assert.Equal(1, graph.WaysFrom(1));
    }

    [Fact]
    public void A_walk_stops_at_a_state_left_for_a_shorter_run()
    {
        var graph = Following(9);
        On(graph, 0, 1);
        Assert.Equal(1, graph.Failed());
        graph.Follow(0, 0, true);
        Assert.False(On(graph, 1, 1));
        Assert.Equal(new StateGraph.Walked(true, 1), graph.Ended([]));
        // taken by a run straight to it, it's as any other
        graph.Took(1, Step(0), 0);
        graph.Follow(0, 0, true);
        Assert.True(On(graph, 2, 1));
    }

    [Fact]
    public void A_run_that_failed_on_its_first_way_took_none()
    {
        var graph = Following(9);
        Assert.Equal((0, 0), (graph.Failed(), graph.Failed()));
    }

    [Fact]
    public void A_step_that_draws_nothing_is_a_way_too()
    {
        var graph = new StateGraph(9);
        graph.Took(0, [], 0);
        Assert.Equal([1], graph.StepsFrom(0));
        Assert.Null(graph.Asks(0));
    }

    [Fact]
    public void States_that_go_on_alike_share_their_steps()
    {
        var graph = new StateGraph(99);
        foreach (var state in Enumerable.Range(0, 3))
        {
            foreach (var value in Enumerable.Range(0, 3))
            {
                graph.Took(state, Step((ulong)value), state + 1);
            }
        }
        Assert.Equal([1, 2, 3], graph.StepsFrom(0));
        Assert.Equal([1, 2, 3], graph.StepsFrom(2));
        // others after the same step are found again too
        graph.Took(3, Step(1), 4);
        graph.Took(4, Step(1), 5);
        graph.Took(5, Step(2), 0);
        Assert.Equal([4], graph.StepsFrom(3));
        Assert.Equal([4], graph.StepsFrom(4));
        Assert.Equal([5], graph.StepsFrom(5));
        Assert.Equal(Step(1), graph.Choices(graph.StepOf(new Way(1, 1))));
        Assert.Equal((true, false), (graph.Taken(new Way(1, 2)), graph.Taken(new Way(1, 3))));
        Assert.Null(graph.Asks(1));
        Assert.Equal(2UL, Assert.Single(graph.Asks(3)!).Value);
    }

    [Fact]
    public void The_run_that_took_a_way_is_the_one_sent_and_the_ways_before_it()
    {
        var graph = Following(9);
        On(graph, 0, 1);
        On(graph, 0, 0);
        On(graph, 1, 1);
        Assert.Equal(3, graph.Failed());
        // the way it failed on is taken by a run straight to it
        graph.Took(0, Step(2), 1);
        graph.Took(1, Step(1), 1);
        Assert.Equal((0, "0:0 1:0"), Before(graph, new Way(0, 1)));
        Assert.Equal((0, ""), Before(graph, new Way(0, 2)));
        Assert.Equal((1, ""), Before(graph, new Way(1, 1)));
        // no run took it
        Assert.Equal((1, ""), Before(graph, new Way(1, 2)));
    }

    private static (int Sent, string Ways) Before(StateGraph graph, Way way)
    {
        var (sent, ways) = graph.Before([0, 1], way);
        return (sent, string.Join(" ", ways.Select(taken => $"{taken.State}:{taken.Nth}")));
    }
}
