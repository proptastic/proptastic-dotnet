using System;
using System.Collections.Generic;
using System.Linq;
using Proptastic.Choices;

namespace Proptastic;

/// <summary>
/// The shrinker: a failing try's choices made as small as they go while the property still fails
/// the same way, knowing nothing of the domains that read them but each choice's bound and each
/// draw's span. A port of Java's <c>Shrinker</c>, by way of Swift's, pass for pass, so every
/// edition shrinks a failure to the same input through the same candidates (decision 176, the
/// contract's <c>shrinks.traces</c>).
///
/// A candidate is kept when the property still fails on it and the choices it drew are simpler.
/// The passes repeat until none makes progress or the budget is spent, and a candidate tried once
/// isn't run again, as it can't come out simpler than it did.
/// </summary>
internal sealed partial class Shrinker
{
    /// <summary>The most runs shrinking spends on one failure, as Java's.</summary>
    internal const int Budget = 2_000;

    /// <summary>The longest run of choices deleted or zeroed as a run: an element of up to 8 choices goes in one deletion.</summary>
    internal const int LongestRun = 8;

    /// <summary>How far below a choice stepping down looks for a value that fails.</summary>
    internal const ulong StepsDown = 8;

    /// <summary>What an item is, to gather or to sort: an element, an entry or a step, as the spans say.</summary>
    internal static readonly Label[] ItemLabels = [Label.Element, Label.Entry, Label.Step];

    private readonly Func<Choice[], Ran> test;
    /// <summary>The most runs: lowered only while amounts move, for their turn (decision 212).</summary>
    private int budget;

    /// <summary>Every candidate run so far: one that passed, or came out no simpler, would again.</summary>
    private readonly HashSet<Choice[]> tried = new(ChoicesComparer.Instance);

    /// <summary>Whether this shrinks from another's edges, so it doesn't do so again.</summary>
    private readonly bool nested;

    internal Shrinker(Typed start, int budget, Func<Choice[], Ran> test, bool nested = false)
    {
        Current = start;
        this.budget = budget;
        this.test = test;
        this.nested = nested;
    }

    /// <summary>The best so far.</summary>
    internal Typed Current { get; private set; }

    internal int Runs { get; private set; }

    internal int Steps { get; private set; }

    /// <summary>The smallest failing choices found from <paramref name="start"/> within <paramref name="budget"/> runs of <paramref name="test"/>.</summary>
    internal static Shrunk Shrink(Typed start, Func<Choice[], Ran> test, int budget = Budget)
    {
        var shrinker = new Shrinker(start, budget, test);
        shrinker.Run();
        return new Shrunk(shrinker.Current, shrinker.Steps, shrinker.Runs);
    }

    /// <summary>
    /// The smallest failing choices found from <paramref name="start"/> within
    /// <paramref name="budget"/> runs of <paramref name="test"/>, as a property shrinks: the
    /// numbers ranked along the way (decision 203), and the property's draws brought together
    /// after the round in which each <see cref="RelatedEvery"/> runs have gone by, and once it's
    /// stuck (decision 193); once that's stuck too, two places changed at once (decisions 202, 203
    /// and 204), then a recursive value's shape, each candidate tree run by
    /// <paramref name="branched"/> (decision 207); then shrunk again from there while any makes
    /// them simpler, within twice the budget for a recursive value. The contract's traces follow
    /// <see cref="Shrink"/>, which this adds to, outside the shared passes.
    /// </summary>
    internal static Shrunk ShrinkRelated(Typed start, Func<Choice[], Ran> test, int budget = Budget, Func<Branches, Ran>? branched = null)
    {
        var most = Branches.Applies(start) ? budget * Branching : budget;
        // A test that can't run a tree says each passed.
        branched ??= _ => Ran.Passing();
        var shrunk = new Shrunk(start, 0, 0);
        int steps;
        do
        {
            var shrinker = new Shrinker(shrunk.Choices, most - shrunk.Runs, test);
            shrinker.RunRelating();
            shrunk = shrunk.Then(new Shrunk(shrinker.Current, shrinker.Steps, shrinker.Runs));
            steps = shrunk.Steps;
            shrunk = shrunk.Then(Related(shrunk.Choices, test, most - shrunk.Runs));
            if (shrunk.Steps == steps)
            {
                shrunk = shrunk.Then(Together(shrunk.Choices, test, most - shrunk.Runs));
            }
            if (shrunk.Steps == steps)
            {
                shrunk = shrunk.Then(Reshaped(shrunk.Choices, branched, most - shrunk.Runs));
            }
        }
        // Once the budget is spent, nothing runs, so nothing takes a step.
        while (shrunk.Steps != steps);
        return shrunk;
    }

    /// <summary>Round after round, until one makes no progress or the budget is spent.</summary>
    internal void Run()
    {
        while (Round())
        {
        }
    }

    /// <summary>
    /// <see cref="Run"/>, the numbers ranked before the first round and after each (decision 203),
    /// and the draws brought together (decision 193), then an amount moved from a number to the
    /// next (decision 212), then the best's plain form tried (decision 215), each
    /// <see cref="RelatedEvery"/> runs.
    /// </summary>
    internal void RunRelating()
    {
        var next = RelatedEvery;
        Renumber();
        while (Round())
        {
            Renumber();
            if (Runs >= next)
            {
                // On this shrinker, so nothing it has tried runs again.
                while (RelateDraws())
                {
                }
                // Then an amount moved between numbers, from the best that left (decision 212).
                MoveAmounts();
                // Then the best's plain form, once, as a pass that's never stuck can keep it from
                // its turn in a round (decision 215).
                Plainer();
                next = Runs + RelatedEvery;
            }
        }
    }

    /// <summary>A round of every pass, then, where none made progress, the dearer ones: whether any did.</summary>
    private bool Round() =>
        Shared() || LowerTogether() || Rarely() || Plainer() || AmongEdges();

    /// <summary>One round of the passes every round runs, whether or not one before it made progress.</summary>
    private bool Shared()
    {
        var progress = DeleteRuns();
        progress = DeleteLongSpans() || progress;
        // Before the passes that cost runs for each item, so there are fewest of them.
        progress = GatherEach() || progress;
        progress = ZeroRuns() || progress;
        progress = ZeroLongSpans() || progress;
        progress = SortItems() || progress;
        progress = LowerEach() || progress;
        progress = FillLater() || progress;
        progress = SwapCloser() || progress;
        return SwapForAs() || progress;
    }

    /// <summary>
    /// The dearest passes, and rarely needed: only once the others are stuck. Lowering what
    /// filters drew comes first, then the sparse probes, so stepping down starts from the nearest
    /// failing value they find.
    /// </summary>
    private bool Rarely()
    {
        var progress = LowerFilteredEach();
        progress = DivideEach() || progress;
        progress = ScanEachUp() || progress;
        progress = StepEachDown() || progress;
        progress = LowerWideEach() || progress;
        progress = MergeElements() || progress;
        return LowerSizes() || progress;
    }

    internal bool Spent => Runs >= budget;

    /// <summary>How many choices the best so far has.</summary>
    internal int Count => Current.Choices.Length;

    internal ulong Value(int at) => Current.Choices[at].Value;

    internal ulong BoundAt(int at) => Current.Choices[at].Bound;

    /// <summary>
    /// Whether <paramref name="candidate"/> fails, simpler than the best so far: then what it drew
    /// is the best. Not run once the budget is spent, and not run if it was tried before.
    /// </summary>
    internal bool Attempt(Choice[] candidate) => RunCandidate(candidate)?.Taken ?? false;

    /// <summary>A candidate run: whether it became the best, and what it drew.</summary>
    internal sealed record Outcome(bool Taken, Ran Ran);

    /// <summary>Runs <paramref name="candidate"/>, the best from now if it fails and is simpler; null where it ran before or the budget is spent.</summary>
    internal Outcome? RunCandidate(Choice[] candidate)
    {
        if (Spent || !tried.Add(candidate))
        {
            return null;
        }
        Runs++;
        var ran = test(candidate);
        if (!ran.Failed || ran.Drawn is not { } drawn || !Simplicity.Simpler(drawn, Current))
        {
            return new Outcome(false, ran);
        }
        Current = drawn;
        Steps++;
        return new Outcome(true, ran);
    }

    /// <summary>The best with the choice at <paramref name="at"/> made <paramref name="value"/>.</summary>
    internal bool AttemptAt(int at, ulong value) => AttemptValues((at, value));

    /// <summary>The best with each value written in, if each place is still in it.</summary>
    internal bool AttemptValues(params (int At, ulong Value)[] values)
    {
        if (values.Any(pair => pair.At >= Count))
        {
            return false;
        }
        Choice[] candidate = [.. Current.Choices];
        foreach (var (at, value) in values)
        {
            candidate[at] = candidate[at] with { Value = value };
        }
        return Attempt(candidate);
    }

    /// <summary>
    /// The best's edges each drawn by its domain's plain path, the same values: tried once the
    /// other passes are stuck, so an edge has shrunk among its kind, and taken, as no edge is
    /// simpler, so the passes go on from the plain choices to any smaller value that fails.
    /// </summary>
    private bool Plainer() => Current.Plain is { } plain && Attempt(plain);

    /// <summary>
    /// The best's plain values that are edges each drawn as that edge, shrunk again from there with
    /// what's left of the budget, and taken if what that finds is simpler: so a value only an edge
    /// gives shrinks among the edges whether it was found plainly or as an edge.
    /// </summary>
    private bool AmongEdges()
    {
        if (Current.AsEdges is not { } asEdges || nested || Spent)
        {
            return false;
        }
        Runs++;
        var ran = test(asEdges);
        if (!ran.Failed || ran.Drawn is not { } start)
        {
            return false;
        }
        var inner = new Shrinker(start, budget - Runs, test, nested: true);
        inner.Run();
        Runs += inner.Runs;
        if (!Simplicity.Simpler(inner.Current, Current))
        {
            return false;
        }
        Current = inner.Current;
        Steps += inner.Steps + 1;
        return true;
    }
}
