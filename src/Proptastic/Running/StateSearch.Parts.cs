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

        /// <summary>
        /// The step a run one step longer took, of all it has <paramref name="drawn"/>. A run that
        /// <paramref name="ended"/> read a last choice saying no step follows, but at the longest
        /// there is; one that was discarded stopped at the step.
        /// </summary>
        internal Choice[] Took(Choice[] drawn, bool ended)
        {
            var stops = ended && Steps + 1 < Stateful.Script<object>.Most ? 1 : 0;
            return drawn[(Choices.Length + 1)..(drawn.Length - stops)];
        }
    }

    /// <summary>A way a run takes, and the step it takes it with, by its place in the graph's tree.</summary>
    private readonly record struct Leg(StateGraph.Way Way, int Step);

    /// <summary>How a state is first reached, <paramref name="Steps"/> in: by the way <paramref name="By"/>, from the state at <paramref name="Before"/> in the order.</summary>
    private readonly record struct First(int State, int Before, Leg By, int Steps);

    /// <summary>One of the other runs to a state: where the state is in the order, and the way it came by.</summary>
    private readonly record struct Other(int To, StateGraph.Way By);

    /// <summary>Where the search is: what it runs next, and what it makes of how that went.</summary>
    private abstract record At
    {
        internal abstract Choice[] Next(StateSearch search);

        /// <summary>The run ended at <paramref name="to"/>, null where it was discarded: tells <paramref name="search"/> to go on.</summary>
        internal abstract void Went(StateSearch search, Choice[] drawn, int? to);
    }

    /// <summary>No step taken: the state at the start, which a second run must reach again.</summary>
    private sealed record Starting(bool Again) : At
    {
        internal override Choice[] Next(StateSearch search) => [];

        internal override void Went(StateSearch search, Choice[] drawn, int? to) => search.Started(this, to);
    }

    /// <summary>Each way on from the shortest run to the state at <paramref name="Place"/> in the order.</summary>
    private sealed record Visiting(int Place) : At
    {
        // the search goes on from a state only while it has a way to ask for
        internal override Choice[] Next(StateSearch search) => search.from.Then(search.graph.Asks(search.order[Place].State)!);

        internal override void Went(StateSearch search, Choice[] drawn, int? to)
        {
            search.graph.Took(search.order[Place].State, search.from.Took(drawn, to is not null), to ?? StateGraph.Nowhere);
            search.GoOn(Place);
        }
    }

    /// <summary>
    /// One step more after another run to <paramref name="State"/>, <paramref name="From"/>, which
    /// takes the ways of <paramref name="Path"/>: <paramref name="Taking"/> its choices so far and
    /// which way on it is, counted from 0, to compare with the state's own.
    /// </summary>
    private sealed record ComparingOn(int State, List<Leg> Path, Reaching From, (Choice[] Choices, int Way) Taking) : At
    {
        internal ComparingOn OnTo(Choice[] following) => this with { Taking = (following, Taking.Way + 1) };

        internal override Choice[] Next(StateSearch search) => From.Then(Taking.Choices);

        internal override void Went(StateSearch search, Choice[] drawn, int? to) => search.Alike(this, From.Took(drawn, to is not null), to);
    }

    /// <summary>
    /// The ways of a run that didn't reach the state they led to before, <paramref name="Path"/>:
    /// the first <paramref name="Ways"/> of them are run to next, and then, where each leads where
    /// it did, the search goes on as <paramref name="Then"/>.
    /// </summary>
    private sealed record Retracing(List<Leg> Path, int Ways, At Then) : At
    {
        internal override Choice[] Next(StateSearch search) => search.Along(Path.GetRange(0, Ways)).Choices;

        internal override void Went(StateSearch search, Choice[] drawn, int? to) => search.Retraced(this, to);
    }

    /// <summary>The run a walk failed on, which no shorter run did, again: how the property ends.</summary>
    private sealed record BreakingAgain(Choice[] Broke) : At
    {
        internal override Choice[] Next(StateSearch search) => Broke;

        internal override void Went(StateSearch search, Choice[] drawn, int? to) =>
            throw new InvalidOperationException("a run that failed on a walk is how the property ends");
    }

    /// <summary>
    /// Two runs to <paramref name="State"/> that go on from it differently, run again to be shown:
    /// each with the step they differ at, none where the run can't take it. Where the first, the
    /// state's shortest, may not go on as it's said to, <paramref name="Longer"/> is the run that
    /// did, and where the step it's said to take led.
    /// </summary>
    private sealed record Showing(int State, (Differing One, Differing Another) Runs, (Reaching Run, int? To)? Longer) : At
    {
        internal Queue<Choice[]> Left { get; } = new([.. Runs.One.ToRun(), .. Runs.Another.ToRun()]);

        internal List<Ran> Shown { get; } = [];

        internal override Choice[] Next(StateSearch search) => Left.Peek();

        internal override void Went(StateSearch search, Choice[] drawn, int? to) => search.Showed(this, drawn, to);

        /// <summary>Whether the first run, shown, went another way than it's said to, the last of it <paramref name="drawn"/>.</summary>
        internal bool Strays(Choice[] drawn)
        {
            if (Longer is not { } longer || Shown.Count != 2)
            {
                return false;
            }
            var asked = Runs.One.ToRun().Last();
            return (Shown[0].To, Shown[1].To) != (State, longer.To) || !Values(drawn).Take(asked.Length).SequenceEqual(Values(asked));
        }
    }

    /// <summary>A run, and the step it's to be shown taking.</summary>
    private sealed record Differing(Reaching From, Choice[]? Step)
    {
        /// <summary>The runs that show it: up to the step, then with it.</summary>
        internal IEnumerable<Choice[]> ToRun() => Step is null ? [From.Choices] : [From.Choices, From.Then(Step)];
    }

    /// <summary>What a run shown again took, and the place it ended at.</summary>
    private sealed record Ran(IReadOnlyList<string> Taken, int? To);

    private static IEnumerable<ulong> Values(Choice[] choices) => choices.Select(choice => choice.Value);

    /// <summary>The search can't say it visited every state: its header, its facts and its hint say why.</summary>
    internal sealed class Stopped(string header, IReadOnlyList<Fact> facts, string hint) : Exception(header)
    {
        /// <summary>What the property <paramref name="test"/> fails with, <paramref name="width"/> wide.</summary>
        internal string Rendered(string test, int width) => Block.Of($"{test} failed: {Message}", facts, [hint], width);
    }
}
