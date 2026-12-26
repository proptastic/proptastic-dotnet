using System;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.ExceptionServices;
using System.Threading;
using Proptastic.Sync;

namespace Proptastic.Stateful;

/// <summary>
/// Code of the steps proptastic runs with no schedule around it, the first steps and the steps it
/// takes again one at a time, run alone on a thread of its own: a wait the build step rewrote that
/// only another thread could end throws, and a step that waits for good on one it didn't, as a
/// blocking collection's, fails the check rather than hang it.
/// </summary>
internal static class Guarded
{
    /// <summary>
    /// Runs <paramref name="body"/> on a thread from <paramref name="hands"/>, in this thread's
    /// context, waiting for it as long as a thread on a schedule is waited for: whether it came back,
    /// with what it gave, throwing what it threw. One that doesn't come back is left running.
    /// </summary>
    internal static bool Ran<T>(Hands hands, Func<T> body, [MaybeNullWhen(false)] out T given)
    {
        // Waited for as long as a schedule is, the body fails as stuck, which says more than a hang.
        using var untimed = Proptastic.Search.Watch.OwnDeadline();
        var hand = hands.Taken(1)[0];
        var context = ExecutionContext.Capture();
        var back = new ManualResetEventSlim();
        var (result, thrown) = (default(T), (ExceptionDispatchInfo?)null);
        hand.Give(() =>
        {
            (result, thrown) = Alone(context, body);
            back.Set();
        });
        if (!back.Wait(Schedules.StuckAfter))
        {
            given = default;
            return false;
        }
        back.Dispose();
        hands.Kept([hand], new System.Collections.Generic.HashSet<int>());
        thrown?.Throw();
        // the body came back without throwing, so result is what it returned
        given = result!;
        return true;
    }

    /// <summary>Runs <paramref name="body"/> on this thread, a schedule of its own, in <paramref name="context"/>: what it gave, or what it threw.</summary>
    private static (T? Result, ExceptionDispatchInfo? Thrown) Alone<T>(ExecutionContext? context, Func<T> body)
    {
        Scheduling.Current = new Solo();
        try
        {
            return (context is null ? body() : In(context, body), null);
        }
        // What the body threw is the caller's, thrown there.
#pragma warning disable CA1031
        catch (Exception failed)
#pragma warning restore CA1031
        {
            return (default, ExceptionDispatchInfo.Capture(failed));
        }
        finally
        {
            Scheduling.Current = null;
        }
    }

    private static T In<T>(ExecutionContext context, Func<T> body)
    {
        var result = default(T);
        ExecutionContext.Run(context, _ => result = body(), null);
        // Run runs the body before it returns, so result is what the body returned
        return result!;
    }
}
