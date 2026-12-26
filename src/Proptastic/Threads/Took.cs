using System;
using System.Collections.Generic;

namespace Proptastic.Stateful;

/// <summary>How a step taken on threads ended, as the steps one at a time must end too (decision 39).</summary>
internal enum Ended
{
    /// <summary>Done, having recorded nothing.</summary>
    Done,

    /// <summary>Done, having recorded what it saw with <c>Record(…)</c>.</summary>
    Answered,

    /// <summary>Skipped: its precondition didn't hold, or its handle wasn't live.</summary>
    Skipped,

    /// <summary>It threw, named by the exception's type and message (the <c>threw</c> binding, E11): on threads an ending like any other.</summary>
    Threw,

    /// <summary>It failed an assertion: the step's own failure.</summary>
    Failed,
}

/// <summary>How taking a step on threads went: how it ended, what it recorded or threw.</summary>
internal sealed record Took(Ended Ending, Answer? Answer = null, string? Error = null, Exception? Thrown = null)
{
    /// <summary>The handles it kept, in order.</summary>
    internal IReadOnlyList<KeptHandle> Kept { get; init; } = [];

    internal static readonly Took Done = new(Ended.Done);

    internal static readonly Took Skipped = new(Ended.Skipped);

    /// <summary>
    /// How it ended, as an interleaving shows it under the step: <c>true</c>, <c>skipped</c>,
    /// <c>threw TooMuch: 60 is too much</c>; nothing when it was just done, or failed, which the
    /// failure says.
    /// </summary>
    internal string? Shown => this switch
    {
        { Ending: Ended.Answered, Answer: { } answer } => answer.Shown,
        { Ending: Ended.Skipped } => "skipped",
        { Ending: Ended.Threw } => "threw " + Error,
        _ => null,
    };

    /// <summary>Whether it ended as <paramref name="other"/> did: a failure is never the same as another.</summary>
    internal bool Same(Took other) =>
        Ending == other.Ending && Ending != Ended.Failed && Error == other.Error && Equals(Answer?.Value, other.Answer?.Value);
}

/// <summary>A value a step recorded: compared with another by its type's equality, and shown as a failure shows a value, <c>true</c>, <c>"alice"</c>.</summary>
internal sealed record Answer(object? Value, string Shown)
{
    internal static Answer Of(object? value) => new(value, Report.Shown.Of(value).Flat);
}

/// <summary>Where a step on threads records what it saw, while it runs: on the thread that takes it.</summary>
internal static class Recording
{
    [ThreadStatic]
    private static Answer?[]? slot;

    /// <summary>Records <paramref name="value"/> for the step running on this thread, if one is: the last recorded is what it saw.</summary>
    internal static void Record(object? value)
    {
        if (slot is { } open)
        {
            open[0] = Answer.Of(value);
        }
    }

    /// <summary>Runs <paramref name="take"/> with a slot open for what it records: what it recorded last.</summary>
    internal static Answer? Recorded(Action take)
    {
        var outer = slot;
        slot = new Answer?[1];
        try
        {
            take();
            return slot[0];
        }
        finally
        {
            slot = outer;
        }
    }
}

/// <summary>Steps taken one at a time, or on a schedule's thread: how each went.</summary>
internal static class StepsTaken
{
    /// <summary>
    /// Takes <paramref name="drawn"/> on <paramref name="state"/>, its handles from
    /// <paramref name="pool"/>, if its precondition allows it: how it ended. A failed assertion is
    /// its own failure, as on one thread; any other exception is an ending.
    /// </summary>
    internal static Took Took<TState>(Steps<TState> steps, DrawnStep<TState> drawn, TState state, Pool pool)
    {
        var allowed = true;
        Answer? answer = null;
        // The precondition is the steps' code too: one that throws ends the step as the step would.
        var (kept, thrown) = pool.Taken(() =>
        {
            allowed = steps.Kinds[drawn.Kind].Allows(state, drawn);
            answer = allowed ? Recording.Recorded(() => drawn.Take(state)) : null;
        });
        if (!allowed && thrown is null)
        {
            return Stateful.Took.Skipped;
        }
        return thrown switch
        {
            null when kept.Count > 0 => new Took(answer is null ? Ended.Done : Ended.Answered, answer) { Kept = kept },
            null => answer is null ? Stateful.Took.Done : new Took(Ended.Answered, answer),
            NotLive => Stateful.Took.Skipped,
            HandleTypes or Empty => new Took(Ended.Failed, Thrown: thrown),
            _ when Assertions.Failed(thrown) => new Took(Ended.Failed, Thrown: thrown),
            _ => new Took(Ended.Threw, Error: $"{thrown.GetType().Name}: {thrown.Message}", Thrown: thrown),
        };
    }
}
