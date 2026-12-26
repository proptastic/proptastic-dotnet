using System;
using System.Collections.Generic;
using System.Linq;
using Proptastic.Report;

namespace Proptastic.Stateful;

/// <summary>A search past its budget, as the try it was in fails.</summary>
internal sealed class Unsearchable() : Exception("too many orders of the threads' steps to search: fewer threads or steps would do");

/// <summary>
/// The furthest the search got: the order that fitted, as each step ended, then the step that
/// didn't fit after it and how it ended one at a time; no step when every one fitted but the state
/// ended otherwise. When the step ended as on its thread but broke an invariant, which.
/// </summary>
internal sealed record Closest(IReadOnlyList<string> Fitted, int? Call, string Got, int? Invariant);

/// <summary>
/// One order tried one at a time, as far as it went: the steps that fitted, as they ended, then
/// how it stopped: the step that didn't fit and how it ended alone, <c>withdraw(1) → false</c>,
/// or, <paramref name="Ended"/>, the state that order left, unlike the threads'.
/// </summary>
internal sealed record OrderTried(IReadOnlyList<string> Fitted, string Stopped, bool Ended)
{
    public bool Equals(OrderTried? other) =>
        other is not null && Fitted.SequenceEqual(other.Fitted) && Stopped == other.Stopped && Ended == other.Ended;

    public override int GetHashCode() => HashCode.Combine(Fitted.Count, Stopped, Ended);
}

/// <summary>
/// How the final states of steps on threads are compared, and shown (the <c>stateEquality</c>
/// binding, E10): where the state's type declares its own <c>Equals</c>, as a record does, by it,
/// which keys the search's cache too, by <c>GetHashCode</c>; shown by its text, or said to have
/// none. A state of any other type isn't compared or cached, as its <c>Equals</c> is only whether
/// it's the same object.
/// </summary>
internal static class Compared
{
    /// <summary>Whether states of <paramref name="type"/> are compared: its type declares an <c>Equals(object)</c> of its own.</summary>
    internal static bool Of(Type type) =>
        type.GetMethod(nameof(Equals), [typeof(object)])?.DeclaringType is { } declared && declared != typeof(object) && declared != typeof(ValueType);

    /// <summary><paramref name="state"/>'s text, as a failure shows a state that ended otherwise.</summary>
    internal static string Text(object? state) => Trace.StateText(state) ?? $"{state?.GetType().Name} (no description)";
}

/// <summary>
/// Whether the steps one schedule's threads took could have happened one at a time (decision 39):
/// some order of them that keeps real time, a step that returned before another started coming
/// first, where, taken one at a time on a new state after the same first steps, every step ends as
/// it did on its thread, every invariant holds, and, where states are compared, the state ends
/// equal to the one the threads left. The search is Wing and Gong's (1993), with Lowe's cache of
/// the steps done and the state they left (2017).
/// </summary>
internal sealed class Linearizer<TState>
{
    /// <summary>The most steps taken one at a time while searching, before giving up.</summary>
    internal const int SearchBudget = 200_000;

    private readonly Steps<TState> steps;
    private readonly Threaded<TState> run;
    private readonly IReadOnlyList<int> first;
    private readonly TState shared;
    private readonly HashSet<(ulong, TState)>? seen;
    private Closest? closest;

    /// <summary>The search over the threads' calls in the schedule <paramref name="result"/> of <paramref name="run"/>.</summary>
    internal Linearizer(Steps<TState> steps, Threaded<TState> run, Scheduled<TState> result)
        : this(steps, run, result, (result.First, result.Calls))
    {
    }

    /// <summary>
    /// The search over <paramref name="taken"/>'s calls, after its first steps, in the schedule
    /// <paramref name="result"/> of <paramref name="run"/>, on the state <paramref name="steps"/>
    /// start from.
    /// </summary>
    private Linearizer(Steps<TState> steps, Threaded<TState> run, Scheduled<TState> result, (IReadOnlyList<int> First, IReadOnlyList<Call> Calls) taken)
    {
        this.steps = steps;
        this.run = run;
        (first, Calls) = taken;
        shared = result.State;
        seen = Compared.Of(typeof(TState)) ? [] : null;
    }

    /// <summary>
    /// The search over <paramref name="calls"/>, the first steps' among them, of the schedule
    /// <paramref name="result"/> of <paramref name="run"/>, on the model <paramref name="model"/>'s
    /// steps start from (decision 209): only how each step ended is compared, not the state.
    /// </summary>
    internal static Linearizer<TState> OnModel(Steps<TState> model, Threaded<TState> run, Scheduled<TState> result, IReadOnlyList<Call> calls) =>
        new(model, run, result, ([], calls)) { IsOnModel = true };

    /// <summary>Whether the steps are taken one at a time on a model, not on the code (decision 209): only how each step ended is compared then, not the state they left.</summary>
    internal bool IsOnModel { get; private init; }

    internal IReadOnlyList<Call> Calls { get; }

    /// <summary>How many steps it has taken one at a time.</summary>
    internal int Taken { get; private set; }

    /// <summary>The most it takes: <see cref="SearchBudget"/> but in its own tests.</summary>
    internal int Budget { get; init; } = SearchBudget;

    /// <summary>Every order the search tried and where it stopped, in the order it tried them, each once.</summary>
    internal List<OrderTried> Tried { get; } = [];

    /// <summary>Null if some order fits; else the closest the search came.</summary>
    internal Closest? Check()
    {
        var order = new List<int>();
        return Search(0, order) ? null : closest;
    }

    /// <summary>Whether some order of the steps not <paramref name="done"/>, after <paramref name="order"/>, fits.</summary>
    private bool Search(ulong done, List<int> order)
    {
        if (order.Count == Calls.Count)
        {
            return EndsTheSame(order);
        }
        for (var next = 0; next < Calls.Count; next++)
        {
            if (Placed(next, done, order))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>Whether some order with step <paramref name="next"/> after <paramref name="order"/>, and the rest after it, fits.</summary>
    private bool Placed(int next, ulong done, List<int> order)
    {
        var bit = 1UL << next;
        if ((done & bit) != 0 || !MayGoNext(next, done) || !Fits(next, done | bit, order))
        {
            return false;
        }
        order.Add(next);
        try
        {
            return Search(done | bit, order);
        }
        finally
        {
            order.RemoveAt(order.Count - 1);
        }
    }

    /// <summary>Whether no step still to place returned before step <paramref name="next"/> started.</summary>
    private bool MayGoNext(int next, ulong done) =>
        Enumerable.Range(0, Calls.Count).All(other => (done & (1UL << other)) != 0 || Calls[other].End > Calls[next].Start);

    /// <summary>
    /// Whether step <paramref name="next"/>, after <paramref name="order"/>, ends one at a time as
    /// it did on its thread, with every invariant holding, and leaves a state not already searched
    /// from with the steps <paramref name="done"/>.
    /// </summary>
    private bool Fits(int next, ulong done, List<int> order)
    {
        var (state, pool) = Replayed(order);
        var took = Take(Calls[next], state, pool);
        var (got, broken) = Differed(Calls[next], took, state);
        if (got is null)
        {
            return seen?.Add((done, state)) ?? true;
        }
        Note(order, next, got, broken);
        return false;
    }

    /// <summary>
    /// How <paramref name="took"/>, <paramref name="call"/> taken again one at a time, differed from
    /// the call on its thread: it failed, gave another answer, or broke an invariant, said, with the
    /// invariant's place; null where it didn't.
    /// </summary>
    private (string? Got, int? Broken) Differed(Call call, Took took, TState state)
    {
        if (took is { Ending: Ended.Failed, Thrown: { } thrown })
        {
            return ("failed: " + thrown.Message, null);
        }
        if (!took.Same(call.Took))
        {
            return (took.Shown ?? "", null);
        }
        var index = steps.Invariants.FindIndex(invariant => !invariant.Holds(state));
        int? broken = index >= 0 ? index : null;
        return (broken is { } at ? "broke invariant " + Escaping.Quoted(steps.Invariants[at].Name) : null, broken);
    }

    /// <summary>Whether <paramref name="order"/>, every step placed, leaves the state the threads left, where states are compared; a model's isn't.</summary>
    private bool EndsTheSame(List<int> order)
    {
        if (seen is null || IsOnModel)
        {
            return true;
        }
        var ended = Replayed(order).State;
        if (Equals(ended, shared))
        {
            return true;
        }
        Note(order, null, Compared.Text(ended), null);
        return false;
    }

    /// <summary>A new state with the first steps taken on it, then <paramref name="order"/>'s, one at a time, and the handles they kept.</summary>
    private (TState State, Pool Pool) Replayed(List<int> order)
    {
        var state = steps.Start();
        var pool = new Pool();
        foreach (var index in first)
        {
            StepsTaken.Took(steps, run.First[index], state, pool);
        }
        foreach (var next in order)
        {
            if (++Taken > Budget)
            {
                throw new Unsearchable();
            }
            Take(Calls[next], state, pool);
        }
        return (state, pool);
    }

    private Took Take(Call call, TState state, Pool pool) => StepsTaken.Took(steps, run.Step(call), state, pool);

    /// <summary>The order searched as far as <paramref name="order"/>, stopped at the step <paramref name="call"/>, which got <paramref name="got"/>, or with every step placed, the state ending as <paramref name="got"/>.</summary>
    private void Note(List<int> order, int? call, string got, int? invariant)
    {
        var fitted = order.Select(Said).ToList();
        var text = call is { } at ? $"{Shown(at)} → {got}" : got;
        var stopped = new OrderTried(fitted, text, call is null);
        if (!Tried.Contains(stopped))
        {
            Tried.Add(stopped);
        }
        if (order.Count > (closest?.Fitted.Count ?? -1))
        {
            closest = new Closest(fitted, call, got, invariant);
        }
    }

    /// <summary><c>withdraw(60) → true</c>: the step at <paramref name="index"/> as it ended on its thread.</summary>
    internal string Said(int index) => Calls[index].Took.Shown is { } took ? $"{Shown(index)} → {took}" : Shown(index);

    /// <summary><c>withdraw(60)</c>: the step at <paramref name="index"/>.</summary>
    internal string Shown(int index) => run.Step(Calls[index]).Said.Shown.Flat;

    /// <summary>The state the threads left, as a failure shows it where states are compared.</summary>
    internal string? Left => seen is null ? null : Compared.Text(shared);

    /// <summary>The invariant at <paramref name="index"/>'s name.</summary>
    internal string Invariant(int index) => steps.Invariants[index].Name;
}
