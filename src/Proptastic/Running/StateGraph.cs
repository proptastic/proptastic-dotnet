using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Proptastic.Choices;

namespace Proptastic.Running;

/// <summary>Where a run that a search over every state follows is after a step: asked only where it matters.</summary>
internal interface IStanding
{
    /// <summary>Whether the run has marked a label, so is one to count by itself.</summary>
    bool Marked { get; }

    /// <summary>The place of the state it's at, if the run could end there: a new one if it's new.</summary>
    int Ending();

    /// <summary>The place of the state it's at on its way to where it's sent, or -1 for a new one.</summary>
    int Passing();
}

/// <summary>
/// What a search over every state has found: each state, by its place, the order it was first told
/// in, and where each way on from it leads.
/// <para>
/// A search of millions of ways keeps four bytes for each. States mostly go on alike, so their
/// ways' choices are kept once, as a tree: each step drawn stands after the one that raised to it,
/// and a state keeps the last step taken from it, which says all those before.
/// </para>
/// </summary>
/// <param name="most">The most runs it may take to visit them.</param>
internal sealed class StateGraph(int most)
{
    /// <summary>Where a way whose draw was discarded leads.</summary>
    internal const int Nowhere = int.MaxValue;

    /// <summary>Set on where a way leads when the run that took it went on from there.</summary>
    private const int WentOn = int.MinValue;

    /// <summary>How long a run may go on for, so none is much longer than a run from the start.</summary>
    private static readonly TimeSpan Long = TimeSpan.FromSeconds(1);

    /// <summary>Each state's ways on: the first is the state at the start, the first gone on from.</summary>
    private readonly List<Ways> states = [new() { Placed = 0 }];
    private readonly List<Step> steps = [new([], 0)];

    /// <summary>The steps after a step but the first found.</summary>
    private readonly Dictionary<Fork, int> forks = [];

    /// <summary>The run being followed, if one is.</summary>
    private Walk? walk;

    /// <summary>A state's ways on.</summary>
    private sealed class Ways
    {
        /// <summary>Where each way taken so far leads, in the order <c>.Exhaustively()</c> runs a draw's values.</summary>
        internal List<int> To { get; } = [];

        /// <summary>The step the last way took, by its place in the tree; 0 before any.</summary>
        internal int Last { get; set; }

        /// <summary>Whether a run that went on failed on the next way, left for a run straight to it.</summary>
        internal bool Left { get; set; }

        /// <summary>Where the state is in the order the search goes on from them, -1 for not yet in it.</summary>
        internal int Placed { get; set; } = -1;
    }

    /// <summary>A step in the tree: its choices, and the step before it that raised to it.</summary>
    private sealed class Step(Choice[] choices, int before)
    {
        internal Choice[] Choices => choices;

        internal int Before => before;

        /// <summary>The first step found after it, 0 for none.</summary>
        internal int After { get; set; }
    }

    /// <summary>A step after another, told apart by its choices.</summary>
    private readonly struct Fork(int before, Choice[] choices) : IEquatable<Fork>
    {
        private readonly int before = before;
        private readonly Choice[] choices = choices;

        public bool Equals(Fork other) => before == other.before && choices.AsSpan().SequenceEqual(other.choices);

        public override bool Equals(object? obj) => obj is Fork other && Equals(other);

        public override int GetHashCode()
        {
            var hash = new HashCode();
            hash.Add(before);
            foreach (var choice in choices)
            {
                hash.Add(choice);
            }
            return hash.ToHashCode();
        }
    }

    /// <summary>A way on from a state: the state, and which of its ways.</summary>
    internal readonly record struct Way(int State, int Nth);

    /// <summary>The run being made: where it is, once it's reached the state it was sent to, <paramref name="lead"/> steps in.</summary>
    private sealed class Walk(int sent, int lead, bool goesOn)
    {
        internal int Sent => sent;

        internal int Lead => lead;

        internal long Began { get; } = Stopwatch.GetTimestamp();

        /// <summary>Whether it may go on past the way it was sent to take.</summary>
        internal bool GoesOn { get; set; } = goesOn;

        internal int Steps { get; set; }

        /// <summary>The state it's at, -1 before it's reached the one it was sent to, or where it didn't.</summary>
        internal int At { get; set; } = lead == 0 ? sent : -1;

        /// <summary>Where the last way it took is from, -1 for none.</summary>
        internal int From { get; set; } = -1;

        /// <summary>How many choices its steps so far drew.</summary>
        internal int Drew { get; set; }

        internal int Ways { get; set; }
    }

    /// <summary>How a run that was followed went: whether it reached the state it was sent to, and how many ways it took.</summary>
    internal sealed record Walked(bool Arrived, int Ways);

    /// <summary>The runs made to visit, each way a run took counted as one.</summary>
    internal int Runs { get; private set; }

    /// <summary>Whether as many runs were made as there may be.</summary>
    internal bool Spent => Runs >= most;

    /// <summary>Counts a run that took no way.</summary>
    internal void Ran() => Runs++;

    /// <summary>How many ways were taken from <paramref name="state"/>.</summary>
    internal int WaysFrom(int state) => states[state].To.Count;

    /// <summary>Where a way that was taken leads.</summary>
    internal int Leads(Way way) => states[way.State].To[way.Nth] & ~WentOn;

    /// <summary>Where <paramref name="state"/> is in the order the search goes on from them, or -1.</summary>
    internal int Placed(int state) => states[state].Placed;

    internal void Place(int state, int placed) => states[state].Placed = placed;

    internal bool Taken(Way way) => way.Nth < WaysFrom(way.State);

    /// <summary>The step each way taken from <paramref name="state"/> took, in order.</summary>
    internal int[] StepsFrom(int state)
    {
        var ways = states[state];
        var taken = new int[ways.To.Count];
        var step = ways.Last;
        for (var way = taken.Length - 1; way >= 0; way--)
        {
            taken[way] = step;
            step = steps[step].Before;
        }
        return taken;
    }

    /// <summary>The step a way that was taken took.</summary>
    internal int StepOf(Way way)
    {
        var ways = states[way.State];
        var step = ways.Last;
        for (var past = ways.To.Count - 1; past > way.Nth; past--)
        {
            step = steps[step].Before;
        }
        return step;
    }

    /// <summary>The choices of the step at <paramref name="step"/> in the tree.</summary>
    internal Choice[] Choices(int step) => steps[step].Choices;

    /// <summary>The choices to ask <paramref name="state"/>'s next way for, its last way's as an odometer turns: null once every way was taken.</summary>
    internal Choice[]? Asks(int state)
    {
        var ways = states[state];
        return ways.To.Count == 0 ? [] : Exhaustive.Next(steps[ways.Last].Choices);
    }

    /// <summary>The next way on from <paramref name="state"/>, drawn as <paramref name="step"/>, leads to <paramref name="to"/>.</summary>
    internal void Took(int state, Choice[] step, int to)
    {
        Runs++;
        while (to != Nowhere && to >= states.Count)
        {
            states.Add(new Ways());
        }
        var ways = states[state];
        ways.Last = After(ways.Last, step);
        ways.To.Add(to);
        ways.Left = false;
    }

    /// <summary>The step drawn as <paramref name="choices"/> after the step <paramref name="before"/>, added to the tree if it's new.</summary>
    private int After(int before, Choice[] choices)
    {
        var step = steps[before];
        if (step.After == 0)
        {
            step.After = steps.Count;
        }
        else if (steps[step.After].Choices.AsSpan().SequenceEqual(choices))
        {
            return step.After;
        }
        else if (!forks.TryAdd(new Fork(before, choices), steps.Count))
        {
            return forks[new Fork(before, choices)];
        }
        steps.Add(new Step(choices, before));
        return steps.Count - 1;
    }

    /// <summary>
    /// The next run is sent to <paramref name="state"/>, <paramref name="lead"/> steps in, and
    /// <paramref name="goesOn"/> past the way it takes from there, or stops where it says.
    /// </summary>
    internal void Follow(int state, int lead, bool goesOn) => walk = new Walk(state, lead, goesOn);

    /// <summary>
    /// The run drew one step more, its choices those <paramref name="source"/> drew from
    /// <paramref name="from"/> on, past the flag that says it follows, and is where
    /// <paramref name="standing"/> says: the choices to ask for its next step, where it goes on.
    /// Not once it marked a label, as it's then a run to count by itself.
    /// </summary>
    internal Choice[]? Stepped(Source source, int from, IStanding standing)
    {
        if (walk is not { } run)
        {
            return null;
        }
        run.Steps++;
        run.Drew = source.Mark;
        if (run.Steps == run.Lead)
        {
            run.At = standing.Passing() == run.Sent ? run.Sent : -1;
        }
        return run.Steps > run.Lead && run.At >= 0 && run.GoesOn ? OnFrom(run, source.Since(from), standing) : null;
    }

    /// <summary>The <paramref name="run"/> took a way on, <paramref name="step"/>: the choices to ask for its next step, where it goes on.</summary>
    private Choice[]? OnFrom(Walk run, Choice[] step, IStanding standing)
    {
        var to = standing.Ending();
        (run.From, run.At) = (run.At, to);
        run.Ways++;
        Took(run.From, step, to);
        var asks = Stops(run, standing) || states[to].Left ? null : Asks(to);
        run.GoesOn = asks is not null;
        if (run.GoesOn)
        {
            // the way just taken is the last
            states[run.From].To[^1] |= WentOn;
        }
        return asks;
    }

    private bool Stops(Walk run, IStanding standing) =>
        standing.Marked || run.Steps == Stateful.Script<object>.Most || Spent || TookLong(Stopwatch.GetElapsedTime(run.Began));

    /// <summary>Whether a run that has gone on for <paramref name="time"/> has for as long as it may.</summary>
    internal static bool TookLong(TimeSpan time) => time > Long;

    /// <summary>
    /// The run that was followed ended, having drawn <paramref name="drawn"/>: how it went, or null
    /// if none was. One still to go on when it ended had its next draw discarded.
    /// </summary>
    internal Walked? Ended(Choice[] drawn)
    {
        if (walk is not { } run)
        {
            return null;
        }
        walk = null;
        if (run.GoesOn && run.At >= 0)
        {
            Took(run.At, drawn[Math.Min(run.Drew + 1, drawn.Length)..], Nowhere);
            run.Ways++;
        }
        return new Walked(run.At >= 0, run.Ways);
    }

    /// <summary>
    /// The run that was followed, if one was, failed: how many ways it took first. Where it took
    /// one, the one it failed on is left for a run straight to it, which takes the fewest steps.
    /// </summary>
    internal int Failed()
    {
        var run = walk;
        walk = null;
        if (run is null || run.From < 0)
        {
            return 0;
        }
        states[run.At].Left = true;
        states[run.From].To[^1] &= ~WentOn;
        return run.Ways;
    }

    /// <summary>
    /// The ways the run that took <paramref name="way"/> took before it, from the state it was sent
    /// to: <paramref name="order"/> says which states runs were sent to, in turn.
    /// </summary>
    internal (int Sent, List<Way> Ways) Before(IEnumerable<int> order, Way way)
    {
        var taken = new int[states.Count];
        foreach (var sent in order)
        {
            while (taken[sent] < WaysFrom(sent))
            {
                var run = new List<Way>();
                if (Again(new Way(sent, taken[sent]), taken, way, run))
                {
                    return (sent, run);
                }
            }
        }
        return (way.State, []);
    }

    /// <summary>
    /// Adds to <paramref name="run"/> the ways of the run sent to take <paramref name="next"/>, each
    /// state's first <paramref name="taken"/> having been taken before it: all of them, or those
    /// before <paramref name="way"/>, which it then says it found.
    /// </summary>
    private bool Again(Way next, int[] taken, Way way, List<Way> run)
    {
        while (next != way)
        {
            taken[next.State]++;
            run.Add(next);
            var to = states[next.State].To[next.Nth];
            if ((to & WentOn) == 0)
            {
                return false;
            }
            to &= ~WentOn;
            next = new Way(to, taken[to]);
        }
        return true;
    }
}
