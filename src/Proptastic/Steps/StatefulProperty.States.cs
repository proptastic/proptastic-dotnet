using System;
using Proptastic.Running;
using Proptastic.Stateful;

namespace Proptastic;

public sealed partial record StatefulProperty<TState>
{
    /// <summary>Why steps that visit every state can't run on threads.</summary>
    internal const string NotOnThreads = "proptastic: .InEveryState(…) visits states one step at a time: take it off to run steps on threads";

    /// <summary>Why a limit is refused where no state is to be visited: it would say nothing.</summary>
    private const string Unlimited = "proptastic: .Limit(…) is how many runs .InEveryState(…) may take to visit every state: add that, or say how many random runs to make with .Tries(…)";

    /// <summary>What tells one state from another, where every state is to be visited; else null.</summary>
    private Func<TState, object?>? everyState;

    /// <summary>The most runs that may take, where <c>.Limit(n)</c> says.</summary>
    private int? limit;

    /// <summary>After how many runs they walk on, in place of 100,000: for tests.</summary>
    internal int WalksAfter { get; init; } = Exhaustive.Most;

    /// <summary>Why it can't run: what was refused as it was built, or a limit that says nothing.</summary>
    private string? Refusal => refusal
        ?? (limit < 1 ? $"proptastic: .Limit(n) takes at least 1 run: {limit}"
            : limit is not null && everyState is null ? Unlimited
            : null);

    /// <summary>
    /// Runs the steps to every state they can reach, in place of random tries, so a pass has
    /// checked them all: <c>.InEveryState(desk => desk.Snapshot())</c>. <paramref name="state"/>
    /// gives all that the next step depends on, as a value with <c>Equals</c>, such as a record or
    /// a tuple, and tells one state from another. From each state it takes every step there is to
    /// take, the states fewest steps in first, so the first failure is in as few steps as any. The
    /// seed draws nothing; examples, a saved counterexample and corpus entries run first. A pass
    /// prints <c>passed in every state: 90, the furthest 7 steps in</c>.
    /// <para>
    /// It's for a small model: one with more states than 100,000 runs visit, or as many as
    /// <see cref="Limit"/> says, or with states past 50 steps in, fails, saying how far it got. So
    /// does one whose <paramref name="state"/> leaves out something the next step depends on, where
    /// two runs to a state are seen to go on differently. It doesn't go with <c>.Threads(n)</c>.
    /// </para>
    /// </summary>
    /// <typeparam name="TKey">What tells the states apart.</typeparam>
    /// <param name="state">What the next step depends on, of a state.</param>
    /// <returns>The property, visiting every state.</returns>
    /// <example>
    /// <code>
    /// // Three lamps, each on or off, and never all on: seven states.
    /// var lamps = Steps(() => new System.Collections.Generic.HashSet&lt;int&gt;())
    ///     .Step("press", Integers().AtLeast(1).AtMost(3), (on, lamp) =>
    ///     {
    ///         if (!on.Remove(lamp) &amp;&amp; on.Count &lt; 2)
    ///         {
    ///             on.Add(lamp);
    ///         }
    ///     })
    ///     .Invariant("never all on", on => on.Count &lt; 3);
    /// ForAll(lamps)
    ///     .InEveryState(on => string.Join(",", on.Order()))
    ///     .Check();
    /// </code>
    /// </example>
    public StatefulProperty<TState> InEveryState<TKey>(Func<TState, TKey> state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return this with { everyState = current => state(current) };
    }

    /// <summary>
    /// <see cref="InEveryState{TKey}(Func{TState, TKey})"/> by another name: for all lamps,
    /// omnistatewise.
    /// </summary>
    /// <typeparam name="TKey">What tells the states apart.</typeparam>
    /// <param name="state">What the next step depends on, of a state.</param>
    /// <returns>The property, visiting every state.</returns>
    /// <example>
    /// <code>
    /// var lamp = Steps(() => new bool[1]).Step("press", on => on[0] = !on[0]);
    /// ForAll(lamp).Omnistatewise(on => on[0]).Check();
    /// </code>
    /// </example>
    public StatefulProperty<TState> Omnistatewise<TKey>(Func<TState, TKey> state) => InEveryState(state);

    /// <summary>
    /// The most runs <see cref="InEveryState{TKey}(Func{TState, TKey})"/> may take to visit every
    /// state, in place of 100,000: <c>.InEveryState(…).Limit(1_000_000)</c>. It may take as many
    /// again, up to 100,000, to check that runs to one state go on alike. A model of more states takes
    /// longer: a failure that ran out says how many states it reached.
    /// </summary>
    /// <param name="runs">The most runs to visit every state in, at least 1.</param>
    /// <returns>The property, given that many runs.</returns>
    /// <example>
    /// <code>
    /// var dial = Steps(() => new int[1])
    ///     .Step("turn", Integers().AtLeast(0).AtMost(9), (at, by) => at[0] = (at[0] + by) % 40);
    /// ForAll(dial)
    ///     .InEveryState(at => at[0])
    ///     .Limit(400_000)
    ///     .Check();
    /// </code>
    /// </example>
    public StatefulProperty<TState> Limit(int runs) => this with { limit = runs };

    /// <summary><paramref name="steps"/>, watched for where each run ends where every state is to be visited, and that watch; else as they are, and none.</summary>
    private (Steps<TState> Steps, IPlaces? Places) Visiting(Steps<TState> steps)
    {
        if (everyState is null)
        {
            return (steps, null);
        }
        // a spec follows each run from its start, so none walks on
        var places = new Places<TState>(everyState, limit ?? Exhaustive.Most) { WalksAfter = steps.Watching is null ? WalksAfter : int.MaxValue };
        return (steps with { Watching = places.Watching(steps.Watching) }, places);
    }
}
