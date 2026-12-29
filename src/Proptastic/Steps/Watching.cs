using System;
using System.Collections.Generic;

namespace Proptastic.Stateful;

/// <summary>
/// What checks each step a stateful test's run takes, as a spec it follows does (decision 34):
/// told when a run starts, of each step it takes, and when it ends.
/// </summary>
/// <param name="Start">Whether a run may start from the state; it throws a <see cref="Left"/> where it may not.</param>
/// <param name="Step">Whether the last of the steps taken, the step drawn, which reached the state, is one the spec allows.</param>
internal sealed record Watching<TState>(Action<TState> Start, Action<TState, IReadOnlyList<SaidLater>, DrawnStep<TState>> Step)
{
    /// <summary>
    /// Told that the run drew a step from the source, from the choice it's given on, and took it or
    /// skipped it; only where the steps are drawn as the run goes.
    /// </summary>
    internal Action<Source, int> Drew { get; init; } = (_, _) => { };

    /// <summary>Whether the run, ended with no step failing, followed the spec, where its steps are judged once it ends.</summary>
    internal Action End { get; init; } = () => { };
}

/// <summary>
/// What a run that left the spec it follows fails with: its message, what keys the bug, and what
/// it says once it's shown; and, for a step judged after the run went on, the steps up to it and
/// the state it reached.
/// </summary>
internal sealed class Left(string message, string key, Func<string> more) : Exception(message)
{
    internal string Key => key;

    internal Func<string> More => more;

    internal (IReadOnlyList<Said> Taken, string? State)? Through { get; init; }
}
