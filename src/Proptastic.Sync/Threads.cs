using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace Proptastic.Sync;

/// <summary>
/// Threads the code makes and <c>Parallel</c>'s loops, which proptastic's build step rewrites to
/// call these. On a schedule, a thread the code starts joins it, running its work on itself, and a
/// join waits there; a loop runs its iterations on the calling thread and one it spawns, taking the
/// next item in turn, as <c>Parallel</c> does with two. Off a schedule each is the plain call.
/// </summary>
public static partial class Points
{
    /// <summary>Each thread the rewritten code made, and its work.</summary>
    private static readonly ConditionalWeakTable<Thread, ThreadWork> Made = [];

    /// <summary>What a loop gives on a schedule: one that ran to its end.</summary>
    private static readonly ParallelLoopResult Completed = Parallel.For(0, 0, _ => { });

    /// <summary>In place of <c>new Thread(start)</c>.</summary>
    public static Thread NewThread(ThreadStart start)
    {
        ArgumentNullException.ThrowIfNull(start);
        var work = new ThreadWork(_ => start());
        return work.Made(new Thread(new ThreadStart(work.Run)));
    }

    /// <summary>In place of <c>new Thread(start, maxStackSize)</c>.</summary>
    public static Thread NewThread(ThreadStart start, int maxStackSize)
    {
        ArgumentNullException.ThrowIfNull(start);
        var work = new ThreadWork(_ => start());
        return work.Made(new Thread(new ThreadStart(work.Run), maxStackSize));
    }

    /// <summary>In place of <c>new Thread(start)</c> for a start that takes an argument.</summary>
    public static Thread NewThread(ParameterizedThreadStart start)
    {
        ArgumentNullException.ThrowIfNull(start);
        var work = new ThreadWork(start.Invoke);
        return work.Made(new Thread(new ParameterizedThreadStart(work.Run)));
    }

    /// <summary>In place of <c>new Thread(start, maxStackSize)</c> for a start that takes an argument.</summary>
    public static Thread NewThread(ParameterizedThreadStart start, int maxStackSize)
    {
        ArgumentNullException.ThrowIfNull(start);
        var work = new ThreadWork(start.Invoke);
        return work.Made(new Thread(new ParameterizedThreadStart(work.Run), maxStackSize));
    }

    /// <summary>In place of <c>thread.Start()</c>.</summary>
    public static void ThreadStart(Thread thread) => Begun(thread, null, false);

    /// <summary>In place of <c>thread.Start(parameter)</c>.</summary>
    public static void ThreadStart(Thread thread, object? parameter) => Begun(thread, parameter, true);

    /// <summary>In place of <c>thread.UnsafeStart()</c>.</summary>
    public static void ThreadUnsafeStart(Thread thread) => Begun(thread, null, false);

    /// <summary>In place of <c>thread.UnsafeStart(parameter)</c>.</summary>
    public static void ThreadUnsafeStart(Thread thread, object? parameter) => Begun(thread, parameter, true);

    /// <summary>In place of <c>thread.Join()</c>.</summary>
    public static void ThreadJoin(Thread thread, object? owner) => _ = Joined(thread, owner, Timeout.Infinite, () => Plain(thread.Join));

    /// <summary>In place of <c>thread.Join(millisecondsTimeout)</c>.</summary>
    public static bool ThreadJoin(Thread thread, int millisecondsTimeout, object? owner) => Joined(thread, owner, millisecondsTimeout, () => thread.Join(millisecondsTimeout));

    /// <summary>In place of <c>thread.Join(timeout)</c>.</summary>
    public static bool ThreadJoin(Thread thread, TimeSpan timeout, object? owner) => Joined(thread, owner, Milliseconds(timeout), () => thread.Join(timeout));

    /// <summary>In place of <c>Parallel.For(fromInclusive, toExclusive, body)</c>.</summary>
    public static ParallelLoopResult ParallelFor(int fromInclusive, int toExclusive, Action<int> body) =>
        Looped(Enumerable.Range(fromInclusive, Math.Max(0, toExclusive - fromInclusive)), null, body) ?? Parallel.For(fromInclusive, toExclusive, body);

    /// <summary>In place of <c>Parallel.For(fromInclusive, toExclusive, parallelOptions, body)</c>.</summary>
    public static ParallelLoopResult ParallelFor(int fromInclusive, int toExclusive, ParallelOptions parallelOptions, Action<int> body) =>
        Looped(Enumerable.Range(fromInclusive, Math.Max(0, toExclusive - fromInclusive)), parallelOptions, body)
            ?? Parallel.For(fromInclusive, toExclusive, parallelOptions, body);

    /// <summary>In place of <c>Parallel.For(fromInclusive, toExclusive, body)</c> over longs.</summary>
    public static ParallelLoopResult ParallelFor(long fromInclusive, long toExclusive, Action<long> body) =>
        Looped(Longs(fromInclusive, toExclusive), null, body) ?? Parallel.For(fromInclusive, toExclusive, body);

    /// <summary>In place of <c>Parallel.For(fromInclusive, toExclusive, parallelOptions, body)</c> over longs.</summary>
    public static ParallelLoopResult ParallelFor(long fromInclusive, long toExclusive, ParallelOptions parallelOptions, Action<long> body) =>
        Looped(Longs(fromInclusive, toExclusive), parallelOptions, body) ?? Parallel.For(fromInclusive, toExclusive, parallelOptions, body);

    /// <summary>In place of <c>Parallel.ForEach(source, body)</c>.</summary>
    public static ParallelLoopResult ParallelForEach<TSource>(IEnumerable<TSource> source, Action<TSource> body) =>
        Looped(source, null, body) ?? Parallel.ForEach(source, body);

    /// <summary>In place of <c>Parallel.ForEach(source, parallelOptions, body)</c>.</summary>
    public static ParallelLoopResult ParallelForEach<TSource>(IEnumerable<TSource> source, ParallelOptions parallelOptions, Action<TSource> body) =>
        Looped(source, parallelOptions, body) ?? Parallel.ForEach(source, parallelOptions, body);

    /// <summary>In place of <c>Parallel.Invoke(actions)</c>.</summary>
    public static void ParallelInvoke(Action[] actions)
    {
        if (Looped(actions, null, action => action()) is null)
        {
            Parallel.Invoke(actions);
        }
    }

    /// <summary>In place of <c>Parallel.Invoke(parallelOptions, actions)</c>.</summary>
    public static void ParallelInvoke(ParallelOptions parallelOptions, Action[] actions)
    {
        if (Looped(actions, parallelOptions, action => action()) is null)
        {
            Parallel.Invoke(parallelOptions, actions);
        }
    }

    /// <summary>On a schedule, starts <paramref name="thread"/>'s work as a thread of the schedule's own, on itself; else starts it.</summary>
    private static void Begun(Thread thread, object? parameter, bool given)
    {
        ArgumentNullException.ThrowIfNull(thread);
        if (Scheduling.Current is not { } points || !Made.TryGetValue(thread, out var work))
        {
            PlainStart(thread, parameter, given);
            return;
        }
        work.Name = points.Spawn(
            () =>
            {
                work.Body(parameter);
                return Task.CompletedTask;
            },
            run =>
            {
                work.Host = run;
                PlainStart(thread, parameter, given);
            });
        Names.AddOrUpdate(thread, new LockName(work.Name));
    }

    /// <summary>Starts <paramref name="thread"/> as the code under test asked: with <paramref name="parameter"/> where it was <paramref name="given"/> one.</summary>
    private static void PlainStart(Thread thread, object? parameter, bool given)
    {
        if (given)
        {
            thread.Start(parameter);
        }
        else
        {
            thread.Start();
        }
    }

    /// <summary>On a schedule, waits until the work of <paramref name="thread"/>, one it started there, is done, as another thread moves; else, or after, <paramref name="plain"/>.</summary>
    private static bool Joined(Thread thread, object? owner, int millisecondsTimeout, Func<bool> plain)
    {
        ArgumentNullException.ThrowIfNull(thread);
        if (Scheduling.Current is not { } points || !Made.TryGetValue(thread, out var work) || work.Name is null)
        {
            return plain();
        }
        return points.Until(Named(thread, owner), "waits for", For(millisecondsTimeout), () => work.Finished) && (!thread.IsAlive || plain());
    }

    private static IEnumerable<long> Longs(long fromInclusive, long toExclusive)
    {
        for (var index = fromInclusive; index < toExclusive; index++)
        {
            yield return index;
        }
    }

    /// <summary>
    /// On a schedule, runs <paramref name="body"/> on each of <paramref name="source"/>'s items, on
    /// this thread and, unless <paramref name="options"/> say one at most, one it spawns, each taking
    /// the next item in turn; then throws what the iterations threw, as <c>Parallel</c> does. Null off
    /// a schedule.
    /// </summary>
    private static ParallelLoopResult? Looped<TSource>(IEnumerable<TSource> source, ParallelOptions? options, Action<TSource> body)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(body);
        if (Scheduling.Current is not { } points)
        {
            return null;
        }
        var loop = new Loop<TSource>(source, body, options?.CancellationToken ?? default);
        var helper = options?.MaxDegreeOfParallelism == 1 ? null : Started(points, Done(loop.Run), default);
        loop.Run();
        if (helper is not null)
        {
            TaskWait(helper, null);
        }
        loop.Ended();
        return Completed;
    }

    /// <summary>A thread the rewritten code made: what it runs, and, once started on a schedule, its name and whether its work is done.</summary>
    private sealed class ThreadWork(Action<object?> body)
    {
        /// <summary>What runs the work on the schedule, where it was started on one.</summary>
        internal Action? Host { get; set; }

        internal string? Name { get; set; }

        internal bool Finished { get; private set; }

        internal Thread Made(Thread thread)
        {
            Points.Made.AddOrUpdate(thread, this);
            return thread;
        }

        /// <summary>The thread's own start: the schedule's, where it was started on one.</summary>
        internal void Run() => Run(null);

        internal void Run(object? parameter)
        {
            if (Host is { } host)
            {
                host();
                return;
            }
            body(parameter);
        }

        /// <summary>The work itself, done once it ends, however it ends.</summary>
        internal void Body(object? parameter)
        {
            try
            {
                body(parameter);
            }
            finally
            {
                Finished = true;
            }
        }
    }

    /// <summary>One loop's items, taken in turn under a lock of the schedule's, and what its iterations threw.</summary>
    private sealed class Loop<TSource>(IEnumerable<TSource> source, Action<TSource> body, CancellationToken cancellationToken)
    {
        private readonly object gate = new();
        private readonly List<Exception> thrown = [];
        private IEnumerator<TSource>? items;
        private bool stopped;

        /// <summary>Takes the next item and runs the body on it, until there are none, an iteration throws, or the loop is cancelled.</summary>
        internal void Run()
        {
            while (Next(out var item))
            {
                try
                {
                    body(item);
                }
                catch (Abandoned)
                {
                    throw;
                }
                // What an iteration threw is the loop's, thrown at its end, as Parallel's is.
#pragma warning disable CA1031
                catch (Exception failed)
#pragma warning restore CA1031
                {
                    MonitorEnter(gate, null);
                    thrown.Add(failed);
                    stopped = true;
                    MonitorExit(gate);
                }
            }
        }

        /// <summary>Throws what the loop's iterations threw, or that it was cancelled.</summary>
        internal void Ended()
        {
            items?.Dispose();
            if (thrown.Count > 0)
            {
                throw new AggregateException(thrown);
            }
            cancellationToken.ThrowIfCancellationRequested();
        }

        private bool Next([MaybeNullWhen(false)] out TSource item)
        {
            MonitorEnter(gate, null);
            try
            {
                items ??= source.GetEnumerator();
                if (stopped || cancellationToken.IsCancellationRequested || !items.MoveNext())
                {
                    stopped = true;
                    item = default;
                    return false;
                }
                item = items.Current;
                return true;
            }
            finally
            {
                MonitorExit(gate);
            }
        }
    }
}
