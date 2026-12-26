using System;
using System.Runtime.ExceptionServices;
using System.Threading;

namespace Proptastic.Sync;

// The rewritten code passes a call's own arguments, then its caller to name what it waits on: the
// caller comes last, after a cancellation token, as each call is the .NET one with one more.
#pragma warning disable CA1068

/// <summary>
/// A barrier's waits, which proptastic's build step rewrites to call these. On a schedule, a
/// thread that arrives gives its signal by a thread of its own, as a barrier has no signal that
/// doesn't wait, then waits on the schedule for the phase to end; a wait whose time runs out, once
/// no thread can go on, takes its signal back, as the barrier's own does.
/// </summary>
public static partial class Points
{
    /// <summary>In place of <c>barrier.SignalAndWait()</c>.</summary>
    public static void BarrierSignalAndWait(Barrier barrier, object? owner) =>
        _ = Arrived(barrier, owner, Timeout.Infinite, default) ?? Plain(barrier.SignalAndWait);

    /// <summary>In place of <c>barrier.SignalAndWait(cancellationToken)</c>.</summary>
    public static void BarrierSignalAndWait(Barrier barrier, CancellationToken cancellationToken, object? owner) =>
        _ = Arrived(barrier, owner, Timeout.Infinite, cancellationToken) ?? Plain(() => barrier.SignalAndWait(cancellationToken));

    /// <summary>In place of <c>barrier.SignalAndWait(millisecondsTimeout)</c>.</summary>
    public static bool BarrierSignalAndWait(Barrier barrier, int millisecondsTimeout, object? owner) =>
        Arrived(barrier, owner, millisecondsTimeout, default) ?? barrier.SignalAndWait(millisecondsTimeout);

    /// <summary>In place of <c>barrier.SignalAndWait(timeout)</c>.</summary>
    public static bool BarrierSignalAndWait(Barrier barrier, TimeSpan timeout, object? owner) =>
        Arrived(barrier, owner, timeout, default) ?? barrier.SignalAndWait(timeout);

    /// <summary>In place of <c>barrier.SignalAndWait(millisecondsTimeout, cancellationToken)</c>.</summary>
    public static bool BarrierSignalAndWait(Barrier barrier, int millisecondsTimeout, CancellationToken cancellationToken, object? owner) =>
        Arrived(barrier, owner, millisecondsTimeout, cancellationToken) ?? barrier.SignalAndWait(millisecondsTimeout, cancellationToken);

    /// <summary>In place of <c>barrier.SignalAndWait(timeout, cancellationToken)</c>.</summary>
    public static bool BarrierSignalAndWait(Barrier barrier, TimeSpan timeout, CancellationToken cancellationToken, object? owner) =>
        Arrived(barrier, owner, timeout, cancellationToken) ?? barrier.SignalAndWait(timeout, cancellationToken);

    private static bool? Arrived(Barrier barrier, object? owner, TimeSpan timeout, CancellationToken cancellationToken) =>
        Scheduled(barrier) ? Arrived(barrier, owner, Milliseconds(timeout), cancellationToken) : null;

    /// <summary>On a schedule, this thread arrives at <paramref name="barrier"/> and waits for the phase to end: whether it did. Null off a schedule.</summary>
    private static bool? Arrived(Barrier barrier, object? owner, int millisecondsTimeout, CancellationToken cancellationToken)
    {
        if (!Scheduled(barrier))
        {
            return null;
        }
        var phase = barrier.CurrentPhaseNumber;
        using var signal = new BarrierSignal(barrier);
        return Until(barrier, new Asked(owner, "waits at", millisecondsTimeout, cancellationToken), held => held.CurrentPhaseNumber != phase, () => true) && signal.Passed();
    }

    /// <summary>A barrier's signal, given by a thread of its own, which waits for the phase to end.</summary>
    private sealed class BarrierSignal : IDisposable
    {
        private readonly CancellationTokenSource withdraw = new();
        private readonly Thread signalling;
        private Exception? thrown;

        /// <summary>Signals <paramref name="barrier"/>, and waits until the signal is in: the count of those left drops, or, for the last, the phase ends.</summary>
        internal BarrierSignal(Barrier barrier)
        {
            var (phase, remaining) = (barrier.CurrentPhaseNumber, barrier.ParticipantsRemaining);
            signalling = new Thread(() => Signal(barrier)) { IsBackground = true, Name = "proptastic barrier" };
            signalling.Start();
            SpinWait.SpinUntil(() => barrier.CurrentPhaseNumber != phase || (remaining > 1 && barrier.ParticipantsRemaining < remaining) || !signalling.IsAlive);
        }

        /// <summary>Whether the phase ended for this signal, throwing what the barrier threw, as its action after a phase did.</summary>
        internal bool Passed()
        {
            signalling.Join();
            if (thrown is OperationCanceledException)
            {
                return false;
            }
            if (thrown is not null)
            {
                ExceptionDispatchInfo.Throw(thrown);
            }
            return true;
        }

        /// <summary>Takes the signal back where the phase didn't end, and waits for its thread.</summary>
        public void Dispose()
        {
            withdraw.Cancel();
            signalling.Join();
            withdraw.Dispose();
        }

        private void Signal(Barrier barrier)
        {
            try
            {
                barrier.SignalAndWait(withdraw.Token);
            }
            // What the barrier throws is the arriving thread's, thrown there.
#pragma warning disable CA1031
            catch (Exception failed)
#pragma warning restore CA1031
            {
                thrown = failed;
            }
        }
    }
}
