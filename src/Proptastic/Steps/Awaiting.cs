using System;
using System.Collections.Concurrent;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using Proptastic.Stateful;
using Proptastic.Sync;

namespace Proptastic
{
    public static partial class Properties
    {
        /// <summary>
        /// Takes a step that awaits, <paramref name="step"/>, to its end on this thread, as
        /// <c>.StepAsync</c> takes one: what the step a <c>[StepBuilder]</c> writes for a method
        /// that returns a task calls. Made for the code the step builder writes, so it may change
        /// in any release.
        /// </summary>
        [EditorBrowsable(EditorBrowsableState.Never)]
        public static void Awaited(Func<Task> step)
        {
            ArgumentNullException.ThrowIfNull(step);
            Awaiting.Run(step);
        }
    }
}

namespace Proptastic.Stateful
{
    /// <summary>
    /// Where a step that awaits goes on after each await: the thread that took it, which runs
    /// what the step's awaits post here, one at a time, until the step is done. So a step that
    /// awaits is taken as a step that doesn't, start to end inside its turn; on threads, each time
    /// it goes on after an await is a point where another thread may run, <c>paused at an
    /// await</c>, and while nothing it awaits is done, the other threads run, as a thread it
    /// spawned by <c>Task.Run</c> may be what it awaits. Code the build step didn't rewrite, as a
    /// <c>ConfigureAwait(false)</c> there, runs outside it, as code with no point does.
    /// </summary>
    internal sealed class Awaiting : StepContext
    {
        private readonly BlockingCollection<(SendOrPostCallback Callback, object? State)> posted = [];

        /// <summary>Runs <paramref name="step"/> to its end on this thread, its awaits going on here: it throws what the step threw.</summary>
        internal static void Run(Func<Task> step)
        {
            var outer = Current;
            var awaiting = new Awaiting();
            SetSynchronizationContext(awaiting);
            try
            {
                var task = Started(step);
                task.ContinueWith(_ => awaiting.posted.CompleteAdding(), CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
                awaiting.Pump(Scheduling.Current as Worker);
                task.GetAwaiter().GetResult();
            }
            finally
            {
                SetSynchronizationContext(outer);
                awaiting.posted.Dispose();
            }
        }

        /// <summary>
        /// Runs what the step's awaits post, one at a time, until the step is done. On a schedule,
        /// <paramref name="worker"/>'s, a point before each, and while nothing is posted the other
        /// threads run, as one may be what the step awaits; once none can, it waits for real.
        /// </summary>
        private void Pump(Worker? worker)
        {
            while (true)
            {
                if (!posted.TryTake(out var next))
                {
                    if (posted.IsCompleted)
                    {
                        return;
                    }
                    var onSchedule = worker is not null && worker.Awaits(() => posted.Count > 0 || posted.IsAddingCompleted);
                    if (!onSchedule && !posted.TryTake(out next, Timeout.Infinite))
                    {
                        return;
                    }
                    if (onSchedule)
                    {
                        continue;
                    }
                }
                worker?.Resumes();
                next.Callback(next.State);
            }
        }

        /// <summary>The task <paramref name="step"/> gives, or one that failed with what it threw before its first await.</summary>
        private static Task Started(Func<Task> step)
        {
            try
            {
                return step() ?? Task.CompletedTask;
            }
            // What the step threw is its own failure, whatever it is: the step's play reports it.
#pragma warning disable CA1031
            catch (Exception thrown)
#pragma warning restore CA1031
            {
                return Task.FromException(thrown);
            }
        }

        public override void Post(SendOrPostCallback d, object? state)
        {
            try
            {
                posted.Add((d, state));
            }
            catch (Exception done) when (done is InvalidOperationException or ObjectDisposedException)
            {
                // The step is done: what it left behind runs where nothing waits for it.
                ThreadPool.QueueUserWorkItem(_ => d(state));
            }
        }

        public override void Send(SendOrPostCallback d, object? state) => d(state);

        public override SynchronizationContext CreateCopy() => this;
    }
}
