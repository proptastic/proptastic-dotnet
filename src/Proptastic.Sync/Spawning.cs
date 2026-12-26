using System;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace Proptastic.Sync;

// The rewritten code passes a call's own arguments, then its caller where it names what it waits
// on: the caller comes last, after a cancellation token, as each call is the .NET one with one more.
#pragma warning disable CA1068

/// <summary>
/// What the code starts, which proptastic's build step rewrites to call these: <c>Task.Run</c>,
/// <c>Task.Factory.StartNew</c> and the thread pool's work, each a thread of the schedule's own on
/// one, whose task is done when its work is; and the waits for a task. Off a schedule each is the
/// plain call.
/// </summary>
public static partial class Points
{
    /// <summary>The tasks spawned on a schedule: a wait for one nothing can end is a deadlock, where one for a task from outside it, a timer's, waits for real once no thread can go on.</summary>
    private static readonly ConditionalWeakTable<Task, string> Spawned = [];

    /// <summary>What a wait for a task by its awaiter is for: <c>waits for a task</c>.</summary>
    private static readonly LockName ATask = new("a task");

    /// <summary>In place of <c>Task.Run(action)</c>.</summary>
    public static Task TaskRun(Action action) => TaskRun(action, CancellationToken.None);

    /// <summary>In place of <c>Task.Run(action, cancellationToken)</c>.</summary>
    public static Task TaskRun(Action action, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(action);
        return Scheduling.Current is { } points ? Started(points, Done(action), cancellationToken) : Task.Run(action, cancellationToken);
    }

    /// <summary>In place of <c>Task.Run(function)</c>.</summary>
    public static Task<TResult> TaskRun<TResult>(Func<TResult> function) => TaskRun(function, CancellationToken.None);

    /// <summary>In place of <c>Task.Run(function, cancellationToken)</c>.</summary>
    public static Task<TResult> TaskRun<TResult>(Func<TResult> function, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(function);
        return Scheduling.Current is { } points ? Started(points, () => Task.FromResult(function()), cancellationToken) : Task.Run(function, cancellationToken);
    }

    /// <summary>In place of <c>Task.Run(function)</c> for a function that awaits.</summary>
    public static Task TaskRun(Func<Task?> function) => TaskRun(function, CancellationToken.None);

    /// <summary>In place of <c>Task.Run(function, cancellationToken)</c> for a function that awaits.</summary>
    public static Task TaskRun(Func<Task?> function, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(function);
        return Scheduling.Current is { } points ? Started(points, Awaited(function), cancellationToken) : Task.Run(function, cancellationToken);
    }

    /// <summary>In place of <c>Task.Run(function)</c> for a function that awaits a result.</summary>
    public static Task<TResult> TaskRun<TResult>(Func<Task<TResult>?> function) => TaskRun(function, CancellationToken.None);

    /// <summary>In place of <c>Task.Run(function, cancellationToken)</c> for a function that awaits a result.</summary>
    public static Task<TResult> TaskRun<TResult>(Func<Task<TResult>?> function, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(function);
        return Scheduling.Current is { } points
            ? Started(points, () => function() ?? throw new InvalidOperationException("the function Task.Run was given gave no task"), cancellationToken)
            : Task.Run(function, cancellationToken);
    }

    /// <summary>In place of <c>factory.StartNew(action)</c>.</summary>
    public static Task StartNew(TaskFactory factory, Action action) => StartNew(factory, action, CancellationToken.None);

    /// <summary>In place of <c>factory.StartNew(action, cancellationToken)</c>.</summary>
    public static Task StartNew(TaskFactory factory, Action action, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(factory);
        ArgumentNullException.ThrowIfNull(action);
        return Scheduling.Current is { } points ? Started(points, Done(action), cancellationToken) : factory.StartNew(action, cancellationToken);
    }

    /// <summary>In place of <c>factory.StartNew(action, creationOptions)</c>: on a schedule the options change nothing.</summary>
    public static Task StartNew(TaskFactory factory, Action action, TaskCreationOptions creationOptions)
    {
        ArgumentNullException.ThrowIfNull(factory);
        return Scheduling.Current is null ? factory.StartNew(action, creationOptions) : StartNew(factory, action, CancellationToken.None);
    }

    /// <summary>In place of <c>factory.StartNew(action, cancellationToken, creationOptions, scheduler)</c>: on a schedule it runs there, whatever the scheduler.</summary>
    // The factory, then TaskFactory.StartNew's own parameters: the build step puts this call in
    // place of that one, its arguments already on the stack, so they can't be a type of ours.
    [SuppressMessage("Proptastic.Shape", "PTS002", Justification = "TaskFactory.StartNew's parameters")]
    public static Task StartNew(TaskFactory factory, Action action, CancellationToken cancellationToken, TaskCreationOptions creationOptions, TaskScheduler scheduler)
    {
        ArgumentNullException.ThrowIfNull(factory);
        return Scheduling.Current is null ? factory.StartNew(action, cancellationToken, creationOptions, scheduler) : StartNew(factory, action, cancellationToken);
    }

    /// <summary>In place of <c>factory.StartNew(action, state)</c>.</summary>
    public static Task StartNew(TaskFactory factory, Action<object?> action, object? state) => StartNew(factory, action, state, CancellationToken.None);

    /// <summary>In place of <c>factory.StartNew(action, state, cancellationToken)</c>.</summary>
    public static Task StartNew(TaskFactory factory, Action<object?> action, object? state, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(factory);
        ArgumentNullException.ThrowIfNull(action);
        return Scheduling.Current is { } points ? Started(points, Done(() => action(state)), cancellationToken) : factory.StartNew(action, state, cancellationToken);
    }

    /// <summary>In place of <c>factory.StartNew(action, state, creationOptions)</c>.</summary>
    public static Task StartNew(TaskFactory factory, Action<object?> action, object? state, TaskCreationOptions creationOptions)
    {
        ArgumentNullException.ThrowIfNull(factory);
        return Scheduling.Current is null ? factory.StartNew(action, state, creationOptions) : StartNew(factory, action, state, CancellationToken.None);
    }

    /// <summary>In place of <c>factory.StartNew(action, state, cancellationToken, creationOptions, scheduler)</c>.</summary>
    // The factory, then TaskFactory.StartNew's own parameters: the build step puts this call in
    // place of that one, its arguments already on the stack, so they can't be a type of ours.
    [SuppressMessage("Proptastic.Shape", "PTS002", Justification = "TaskFactory.StartNew's parameters")]
    public static Task StartNew(TaskFactory factory, Action<object?> action, object? state, CancellationToken cancellationToken, TaskCreationOptions creationOptions, TaskScheduler scheduler)
    {
        ArgumentNullException.ThrowIfNull(factory);
        return Scheduling.Current is null ? factory.StartNew(action, state, cancellationToken, creationOptions, scheduler) : StartNew(factory, action, state, cancellationToken);
    }

    /// <summary>In place of <c>factory.StartNew(function)</c>.</summary>
    public static Task<TResult> StartNew<TResult>(TaskFactory factory, Func<TResult> function) => StartNew(factory, function, CancellationToken.None);

    /// <summary>In place of <c>factory.StartNew(function, cancellationToken)</c>.</summary>
    public static Task<TResult> StartNew<TResult>(TaskFactory factory, Func<TResult> function, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(factory);
        ArgumentNullException.ThrowIfNull(function);
        return Scheduling.Current is { } points ? Started(points, () => Task.FromResult(function()), cancellationToken) : factory.StartNew(function, cancellationToken);
    }

    /// <summary>In place of <c>factory.StartNew(function, creationOptions)</c>.</summary>
    public static Task<TResult> StartNew<TResult>(TaskFactory factory, Func<TResult> function, TaskCreationOptions creationOptions)
    {
        ArgumentNullException.ThrowIfNull(factory);
        return Scheduling.Current is null ? factory.StartNew(function, creationOptions) : StartNew(factory, function, CancellationToken.None);
    }

    /// <summary>In place of <c>factory.StartNew(function, cancellationToken, creationOptions, scheduler)</c>.</summary>
    // The factory, then TaskFactory.StartNew's own parameters: the build step puts this call in
    // place of that one, its arguments already on the stack, so they can't be a type of ours.
    [SuppressMessage("Proptastic.Shape", "PTS002", Justification = "TaskFactory.StartNew's parameters")]
    public static Task<TResult> StartNew<TResult>(TaskFactory factory, Func<TResult> function, CancellationToken cancellationToken, TaskCreationOptions creationOptions, TaskScheduler scheduler)
    {
        ArgumentNullException.ThrowIfNull(factory);
        return Scheduling.Current is null ? factory.StartNew(function, cancellationToken, creationOptions, scheduler) : StartNew(factory, function, cancellationToken);
    }

    /// <summary>In place of <c>factory.StartNew(function, state)</c>.</summary>
    public static Task<TResult> StartNew<TResult>(TaskFactory factory, Func<object?, TResult> function, object? state) => StartNew(factory, function, state, CancellationToken.None);

    /// <summary>In place of <c>factory.StartNew(function, state, cancellationToken)</c>.</summary>
    public static Task<TResult> StartNew<TResult>(TaskFactory factory, Func<object?, TResult> function, object? state, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(factory);
        ArgumentNullException.ThrowIfNull(function);
        return Scheduling.Current is { } points ? Started(points, () => Task.FromResult(function(state)), cancellationToken) : factory.StartNew(function, state, cancellationToken);
    }

    /// <summary>In place of <c>factory.StartNew(function, state, creationOptions)</c>.</summary>
    public static Task<TResult> StartNew<TResult>(TaskFactory factory, Func<object?, TResult> function, object? state, TaskCreationOptions creationOptions)
    {
        ArgumentNullException.ThrowIfNull(factory);
        return Scheduling.Current is null ? factory.StartNew(function, state, creationOptions) : StartNew(factory, function, state, CancellationToken.None);
    }

    /// <summary>In place of <c>factory.StartNew(function, state, cancellationToken, creationOptions, scheduler)</c>.</summary>
    // The factory, then TaskFactory.StartNew's own parameters: the build step puts this call in
    // place of that one, its arguments already on the stack, so they can't be a type of ours.
    [SuppressMessage("Proptastic.Shape", "PTS002", Justification = "TaskFactory.StartNew's parameters")]
    public static Task<TResult> StartNew<TResult>(TaskFactory factory, Func<object?, TResult> function, object? state, CancellationToken cancellationToken, TaskCreationOptions creationOptions, TaskScheduler scheduler)
    {
        ArgumentNullException.ThrowIfNull(factory);
        return Scheduling.Current is null ? factory.StartNew(function, state, cancellationToken, creationOptions, scheduler) : StartNew(factory, function, state, cancellationToken);
    }

    /// <summary>In place of <c>ThreadPool.QueueUserWorkItem(callBack)</c>: on a schedule a thread of its own, whose throw fails the schedule, as it would end the process.</summary>
    public static bool QueueUserWorkItem(WaitCallback callBack) => QueueUserWorkItem(callBack, null);

    /// <summary>In place of <c>ThreadPool.QueueUserWorkItem(callBack, state)</c>.</summary>
    public static bool QueueUserWorkItem(WaitCallback callBack, object? state)
    {
        ArgumentNullException.ThrowIfNull(callBack);
        if (Scheduling.Current is not { } points)
        {
            return ThreadPool.QueueUserWorkItem(callBack, state);
        }
        points.Spawn(Done(() => callBack(state)), null);
        return true;
    }

    /// <summary>In place of <c>ThreadPool.QueueUserWorkItem(callBack, state, preferLocal)</c>.</summary>
    public static bool QueueUserWorkItem<TState>(Action<TState> callBack, TState state, bool preferLocal)
    {
        ArgumentNullException.ThrowIfNull(callBack);
        if (Scheduling.Current is not { } points)
        {
            return ThreadPool.QueueUserWorkItem(callBack, state, preferLocal);
        }
        points.Spawn(Done(() => callBack(state)), null);
        return true;
    }

    /// <summary>In place of <c>ThreadPool.UnsafeQueueUserWorkItem(callBack, state)</c>.</summary>
    public static bool UnsafeQueueUserWorkItem(WaitCallback callBack, object? state) =>
        Scheduling.Current is null ? ThreadPool.UnsafeQueueUserWorkItem(callBack, state) : QueueUserWorkItem(callBack, state);

#if NET
    /// <summary>In place of <c>ThreadPool.UnsafeQueueUserWorkItem(callBack, state, preferLocal)</c>.</summary>
    public static bool UnsafeQueueUserWorkItem<TState>(Action<TState> callBack, TState state, bool preferLocal) =>
        Scheduling.Current is null ? ThreadPool.UnsafeQueueUserWorkItem(callBack, state, preferLocal) : QueueUserWorkItem(callBack, state, preferLocal);
#endif

    /// <summary>In place of <c>task.Wait()</c>.</summary>
    public static void TaskWait(Task task, object? owner) => _ = Joined(task, new Asked(owner, "waits for", Timeout.Infinite, default), () => Plain(task.Wait));

    /// <summary>In place of <c>task.Wait(millisecondsTimeout)</c>.</summary>
    public static bool TaskWait(Task task, int millisecondsTimeout, object? owner) => Joined(task, new Asked(owner, "waits for", millisecondsTimeout, default), () => task.Wait(millisecondsTimeout));

    /// <summary>In place of <c>task.Wait(timeout)</c>.</summary>
    public static bool TaskWait(Task task, TimeSpan timeout, object? owner) => Joined(task, new Asked(owner, "waits for", Milliseconds(timeout), default), () => task.Wait(timeout));

    /// <summary>In place of <c>task.Wait(cancellationToken)</c>.</summary>
    public static void TaskWait(Task task, CancellationToken cancellationToken, object? owner) =>
        _ = Joined(task, new Asked(owner, "waits for", Timeout.Infinite, cancellationToken), () => Plain(() => task.Wait(cancellationToken)));

    /// <summary>In place of <c>task.Wait(millisecondsTimeout, cancellationToken)</c>.</summary>
    public static bool TaskWait(Task task, int millisecondsTimeout, CancellationToken cancellationToken, object? owner) =>
        Joined(task, new Asked(owner, "waits for", millisecondsTimeout, cancellationToken), () => task.Wait(millisecondsTimeout, cancellationToken));

    /// <summary>In place of <c>task.Result</c>.</summary>
    public static TResult TaskResult<TResult>(Task<TResult> task, object? owner)
    {
        _ = Joined(task, new Asked(owner, "waits for", Timeout.Infinite, default), () => true);
        return task.Result;
    }

    /// <summary>In place of <c>awaiter.GetResult()</c>, as <c>task.GetAwaiter().GetResult()</c> calls it.</summary>
    public static void AwaiterResult(ref TaskAwaiter awaiter)
    {
        var copy = awaiter;
        if (!copy.IsCompleted && Scheduling.Current is { } points)
        {
            points.Until(ATask, "waits for", Waiting.Timed, () => copy.IsCompleted);
        }
        awaiter.GetResult();
    }

    /// <summary>In place of <c>awaiter.GetResult()</c> for a task of a result.</summary>
    public static TResult AwaiterResult<TResult>(ref TaskAwaiter<TResult> awaiter)
    {
        var copy = awaiter;
        if (!copy.IsCompleted && Scheduling.Current is { } points)
        {
            points.Until(ATask, "waits for", Waiting.Timed, () => copy.IsCompleted);
        }
        return awaiter.GetResult();
    }

    /// <summary>In place of <c>Task.WaitAll(tasks)</c>.</summary>
    public static void WaitAll(Task[] tasks, object? owner) => _ = JoinedAll(tasks, new Asked(owner, "waits for", Timeout.Infinite, default), () => Plain(() => Task.WaitAll(tasks)));

    /// <summary>In place of <c>Task.WaitAll(tasks, millisecondsTimeout)</c>.</summary>
    public static bool WaitAll(Task[] tasks, int millisecondsTimeout, object? owner) =>
        JoinedAll(tasks, new Asked(owner, "waits for", millisecondsTimeout, default), () => Task.WaitAll(tasks, millisecondsTimeout));

    /// <summary>In place of <c>Task.WaitAll(tasks, timeout)</c>.</summary>
    public static bool WaitAll(Task[] tasks, TimeSpan timeout, object? owner) => JoinedAll(tasks, new Asked(owner, "waits for", Milliseconds(timeout), default), () => Task.WaitAll(tasks, timeout));

    /// <summary>In place of <c>Task.WaitAll(tasks, cancellationToken)</c>.</summary>
    public static void WaitAll(Task[] tasks, CancellationToken cancellationToken, object? owner) =>
        _ = JoinedAll(tasks, new Asked(owner, "waits for", Timeout.Infinite, cancellationToken), () => Plain(() => Task.WaitAll(tasks, cancellationToken)));

    /// <summary>In place of <c>Task.WaitAny(tasks)</c>.</summary>
    public static int WaitAny(Task[] tasks, object? owner) => JoinedAny(tasks, new Asked(owner, "waits for", Timeout.Infinite, default), () => Task.WaitAny(tasks));

    /// <summary>In place of <c>Task.WaitAny(tasks, millisecondsTimeout)</c>.</summary>
    public static int WaitAny(Task[] tasks, int millisecondsTimeout, object? owner) =>
        JoinedAny(tasks, new Asked(owner, "waits for", millisecondsTimeout, default), () => Task.WaitAny(tasks, millisecondsTimeout));

    /// <summary>In place of <c>Task.WaitAny(tasks, timeout)</c>.</summary>
    public static int WaitAny(Task[] tasks, TimeSpan timeout, object? owner) => JoinedAny(tasks, new Asked(owner, "waits for", Milliseconds(timeout), default), () => Task.WaitAny(tasks, timeout));

    /// <summary>In place of <c>Task.WaitAny(tasks, cancellationToken)</c>.</summary>
    public static int WaitAny(Task[] tasks, CancellationToken cancellationToken, object? owner) =>
        JoinedAny(tasks, new Asked(owner, "waits for", Timeout.Infinite, cancellationToken), () => Task.WaitAny(tasks, cancellationToken));

    /// <summary>
    /// <paramref name="work"/> started as a thread of the schedule's own: a task done when the work
    /// is, cancelled where it threw for <paramref name="cancellationToken"/>, or before it began.
    /// </summary>
    private static Task<TResult> Started<TResult>(IPoints points, Func<Task<TResult>> work, CancellationToken cancellationToken)
    {
        var done = new TaskCompletionSource<TResult>();
        if (cancellationToken.IsCancellationRequested)
        {
            done.TrySetCanceled(cancellationToken);
            return done.Task;
        }
        var name = points.Spawn(() => Settled(work, done, cancellationToken), null);
        Spawned.AddOrUpdate(done.Task, name);
        Names.AddOrUpdate(done.Task, new LockName(name));
        return done.Task;
    }

    /// <summary>Runs <paramref name="work"/>, settling <paramref name="done"/> as it ends.</summary>
    private static async Task Settled<TResult>(Func<Task<TResult>> work, TaskCompletionSource<TResult> done, CancellationToken cancellationToken)
    {
        try
        {
            done.TrySetResult(await work().ConfigureAwait(true));
        }
        catch (OperationCanceledException cancelled) when (cancelled.CancellationToken == cancellationToken && cancellationToken.IsCancellationRequested)
        {
            done.TrySetCanceled(cancellationToken);
        }
        catch (Abandoned)
        {
            throw;
        }
        // What the work threw is its task's, as Task.Run's is.
#pragma warning disable CA1031
        catch (Exception thrown)
#pragma warning restore CA1031
        {
            done.TrySetException(thrown);
        }
    }

    /// <summary><paramref name="action"/>, as work that gives nothing.</summary>
    private static Func<Task<object?>> Done(Action action) => () =>
    {
        action();
        return Task.FromResult<object?>(null);
    };

    /// <summary><paramref name="function"/>, as work that awaits and gives nothing.</summary>
    private static Func<Task<object?>> Awaited(Func<Task?> function) => async () =>
    {
        if (function() is { } task)
        {
            await task.ConfigureAwait(true);
        }
        return null;
    };

    /// <summary>
    /// On a schedule, waits until <paramref name="task"/> is done, as another thread moves, then
    /// <paramref name="plain"/>: a task spawned on the schedule that nothing can end is a deadlock,
    /// one from outside it is waited for for real once no thread can go on. Off a schedule, <paramref name="plain"/>.
    /// </summary>
    private static bool Joined(Task task, Asked asked, Func<bool> plain) =>
        Joined(task, asked, () => task.IsCompleted, plain);

    private static bool JoinedAll(Task[] tasks, Asked asked, Func<bool> plain) =>
        Joined(tasks, asked, () => Array.TrueForAll(tasks, task => task.IsCompleted), plain);

    private static int JoinedAny(Task[] tasks, Asked asked, Func<int> plain)
    {
        var index = -1;
        _ = Joined(tasks, asked, () => Array.Exists(tasks, task => task.IsCompleted), () => (index = plain()) >= 0);
        return index;
    }

    /// <summary>
    /// On a schedule, waits until <paramref name="done"/>, as another thread moves, then
    /// <paramref name="plain"/>: <paramref name="held"/> is a task, or an array of them.
    /// </summary>
    private static bool Joined(object held, Asked asked, Func<bool> done, Func<bool> plain)
    {
        ArgumentNullException.ThrowIfNull(held);
        if (Scheduling.Current is not { } points || done())
        {
            return plain();
        }
        var tasks = held as Task[] ?? [(Task)held];
        var spawned = Array.TrueForAll(tasks, task => Spawned.TryGetValue(task, out _));
        var waiting = For(asked.MillisecondsTimeout);
        var cancellationToken = asked.CancellationToken;
        var finished = points.Until(Named(held, asked.Owner), asked.Verb, spawned || waiting != Waiting.Untimed ? waiting : Waiting.Timed, () =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            return done();
        });
        return finished || !spawned ? plain() : false;
    }
}
