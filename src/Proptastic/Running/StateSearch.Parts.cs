using System;
using System.Collections.Generic;
using System.Linq;
using Proptastic.Choices;
using Proptastic.Report;

namespace Proptastic.Running;

/// <summary>The parts of the search over every state: the runs it makes, where it is, and why it stops.</summary>
internal sealed partial class StateSearch
{
    /// <summary>The choice that says a run takes one step more, as a stateful run's flag records it.</summary>
    private static readonly Choice Another = new(1, 1);

    /// <summary>A run to a state: the choices up to where its steps end, and how many steps those are.</summary>
    private sealed record Reaching(Choice[] Choices, int Steps)
    {
        internal static readonly Reaching Start = new([], 0);

        /// <summary>This run's choices, then one step more, <paramref name="step"/>.</summary>
        internal Choice[] Then(Choice[] step) => [.. Choices, Another, .. step];
    }

    /// <summary>A way to take one step more: its choices, and the place it ends at, none for a draw discarded.</summary>
    private sealed record Way(Choice[] Step, int? To)
    {
        /// <summary>
        /// Whether another run's step, of the same choices, went where this one did. Their bounds
        /// may differ: a bound that matters gives one run a way the other hasn't.
        /// </summary>
        internal bool GoesAs(Way other) =>
            To == other.To && Step.Select(choice => choice.Value).SequenceEqual(other.Step.Select(choice => choice.Value));
    }

    /// <summary>The way on numbered <paramref name="Way"/>, from 0, from the state at <paramref name="Place"/>: a run to where it ends.</summary>
    private readonly record struct Via(int Place, int Way);

    /// <summary>A state reached: the first run to it, each way on from there, and the other runs to it, by the way each came, as a search keeps many.</summary>
    private sealed class State(Reaching first)
    {
        internal Reaching First => first;

        internal List<Way> Ways { get; } = [];

        internal List<Via> Others { get; } = [];

        /// <summary>The first run to this state, then its way on numbered <paramref name="way"/>.</summary>
        internal Reaching On(int way) => new(First.Then(Ways[way].Step), First.Steps + 1);
    }

    /// <summary>One of the other runs to the state at <paramref name="Place"/>.</summary>
    private sealed record Other(int Place, int Which);

    /// <summary>Where the search is: what it runs next.</summary>
    private abstract record At
    {
        internal abstract Choice[] Next();
    }

    /// <summary>No step taken: the state at the start, which a second run must reach again.</summary>
    private sealed record Starting(bool Again) : At
    {
        internal override Choice[] Next() => [];
    }

    /// <summary>
    /// One step more after the run <paramref name="From"/> to the state at <paramref name="Place"/>,
    /// <paramref name="Taking"/> its choices so far and which way on it is, counted from 0; to
    /// compare it with the ways the state's first run has, when <paramref name="Comparing"/>.
    /// </summary>
    private sealed record Onward(int Place, Reaching From, (Choice[] Choices, int Way) Taking, bool Comparing) : At
    {
        internal int Way => Taking.Way;

        internal static Onward Visiting(int place, Reaching from) => new(place, from, ([], 0), false);

        internal static Onward ToCompare(int place, Reaching from) => new(place, from, ([], 0), true);

        internal Onward OnTo(Choice[] following) => this with { Taking = (following, Way + 1) };

        internal override Choice[] Next() => From.Then(Taking.Choices);

        /// <summary>
        /// The run one step longer, as <paramref name="drawn"/>. A run that <paramref name="ended"/>
        /// read a last choice saying no step follows, but at the longest there is; one whose draw
        /// was discarded stopped at the step.
        /// </summary>
        internal Choice[] Took(Choice[] drawn, bool ended) =>
            drawn[..(drawn.Length - (ended && From.Steps + 1 < Stateful.Script<object>.Most ? 1 : 0))];

        /// <summary>The last step's choices of <paramref name="taken"/>, a run one step on from this one's start.</summary>
        internal Choice[] Step(Choice[] taken) => taken[Math.Min(taken.Length, From.Choices.Length + 1)..];
    }

    /// <summary>
    /// Two runs to the state at <paramref name="Place"/> that go on from it differently, run again
    /// to be shown: each with the step they differ at, none where the run can't take it.
    /// </summary>
    private sealed record Showing(int Place, IReadOnlyList<Differing> Runs, Queue<Choice[]> Left, List<Ran> Shown) : At
    {
        internal static Showing Of(int place, params Differing[] runs)
        {
            var left = new Queue<Choice[]>();
            foreach (var run in runs)
            {
                left.Enqueue(run.From.Choices);
                if (run.Step is { } step)
                {
                    left.Enqueue(run.From.Then(step));
                }
            }
            return new Showing(place, runs, left, []);
        }

        internal override Choice[] Next() => Left.Peek();
    }

    /// <summary>A run, and the step it's to be shown taking.</summary>
    private sealed record Differing(Reaching From, Choice[]? Step);

    /// <summary>What a run shown again took, and the place it ended at.</summary>
    private sealed record Ran(IReadOnlyList<string> Taken, int? To);

    /// <summary>The search can't say it visited every state: its header, its facts and its hint say why.</summary>
    internal sealed class Stopped(string header, IReadOnlyList<Fact> facts, string hint) : Exception(header)
    {
        /// <summary>What the property <paramref name="test"/> fails with, <paramref name="width"/> wide.</summary>
        internal string Rendered(string test, int width) => Block.Of($"{test} failed: {Message}", facts, [hint], width);
    }
}
