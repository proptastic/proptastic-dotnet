using System;
using System.Threading.Tasks;
using Proptastic.Stateful;

namespace Proptastic;

// Each of .StepAsync's arities: one Argument per argument, each of its own type, which params
// would lose: the fluent vocabulary's typed arities, the exception to the four parameters
// (AGENTS.md, 16).
public sealed partial record Steps<TState>
{
    /// <summary>
    /// A step named <paramref name="name"/> that awaits, with nothing to draw, taken by
    /// <paramref name="take"/> on the state: <c>.StepAsync("sync", async store =&gt; await store.SyncAsync())</c>.
    /// It's a step as any <c>.Step</c> adds, taken to its end before the next: its awaits go on on
    /// the thread that took it, one at a time, so <c>Check()</c> runs it, and on threads each
    /// time it goes on after an await is a point where another thread may run, <c>paused at an
    /// await</c>. What it starts by <c>Task.Run</c> is a thread of the schedule's own, where the
    /// build step rewrote it, as is the rest of it past a <c>ConfigureAwait(false)</c>.
    /// </summary>
    public Steps<TState> StepAsync(string name, Func<TState, Task> take)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(take);
        return Adding(new StepName(name), [], values => state => Awaiting.Run(() => take(state)));
    }

    /// <summary>A step that awaits, its argument drawn from <paramref name="first"/>, as the step that awaits of none.</summary>
    public Steps<TState> StepAsync<TFirst>(string name, Argument<TFirst> first, Func<TState, TFirst, Task> take)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(take);
        ArgumentNullException.ThrowIfNull(first);
        return Adding(new StepName(name), [first.Drawer(typeof(TState))], values => state => Awaiting.Run(() => take(state, values.At<TFirst>(0))));
    }

    /// <summary>A step that awaits, of two arguments, as the step that awaits of none.</summary>
    public Steps<TState> StepAsync<TFirst, TSecond>(string name, Argument<TFirst> first, Argument<TSecond> second, Func<TState, TFirst, TSecond, Task> take)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(take);
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        return Adding(new StepName(name), [first.Drawer(typeof(TState)), second.Drawer(typeof(TState))], values => state => Awaiting.Run(() => take(state, values.At<TFirst>(0), values.At<TSecond>(1))));
    }

    /// <summary>A step that awaits, of three arguments, as the step that awaits of none.</summary>
    public Steps<TState> StepAsync<TFirst, TSecond, TThird>(string name, Argument<TFirst> first, Argument<TSecond> second, Argument<TThird> third, Func<TState, TFirst, TSecond, TThird, Task> take)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(take);
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        ArgumentNullException.ThrowIfNull(third);
        return Adding(new StepName(name), [first.Drawer(typeof(TState)), second.Drawer(typeof(TState)), third.Drawer(typeof(TState))], values => state => Awaiting.Run(() => take(state, values.At<TFirst>(0), values.At<TSecond>(1), values.At<TThird>(2))));
    }

    /// <summary>A step that awaits, of four arguments, as the step that awaits of none.</summary>
    public Steps<TState> StepAsync<TFirst, TSecond, TThird, TFourth>(string name, Argument<TFirst> first, Argument<TSecond> second, Argument<TThird> third, Argument<TFourth> fourth, Func<TState, TFirst, TSecond, TThird, TFourth, Task> take)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(take);
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        ArgumentNullException.ThrowIfNull(third);
        ArgumentNullException.ThrowIfNull(fourth);
        return Adding(new StepName(name), [first.Drawer(typeof(TState)), second.Drawer(typeof(TState)), third.Drawer(typeof(TState)), fourth.Drawer(typeof(TState))], values => state => Awaiting.Run(() => take(state, values.At<TFirst>(0), values.At<TSecond>(1), values.At<TThird>(2), values.At<TFourth>(3))));
    }

    /// <summary>A step that awaits, of five arguments, as the step that awaits of none.</summary>
    // One argument per draw, each its own type: the typed arities' exception (AGENTS.md, 16).
    public Steps<TState> StepAsync<TFirst, TSecond, TThird, TFourth, TFifth>(string name, Argument<TFirst> first, Argument<TSecond> second, Argument<TThird> third, Argument<TFourth> fourth, Argument<TFifth> fifth, Func<TState, TFirst, TSecond, TThird, TFourth, TFifth, Task> take)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(take);
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        ArgumentNullException.ThrowIfNull(third);
        ArgumentNullException.ThrowIfNull(fourth);
        ArgumentNullException.ThrowIfNull(fifth);
        return Adding(new StepName(name), [first.Drawer(typeof(TState)), second.Drawer(typeof(TState)), third.Drawer(typeof(TState)), fourth.Drawer(typeof(TState)), fifth.Drawer(typeof(TState))], values => state => Awaiting.Run(() => take(state, values.At<TFirst>(0), values.At<TSecond>(1), values.At<TThird>(2), values.At<TFourth>(3), values.At<TFifth>(4))));
    }

    /// <summary>A step that awaits, of six arguments, as the step that awaits of none.</summary>
    // One argument per draw, each its own type: the typed arities' exception (AGENTS.md, 16).
    public Steps<TState> StepAsync<TFirst, TSecond, TThird, TFourth, TFifth, TSixth>(string name, Argument<TFirst> first, Argument<TSecond> second, Argument<TThird> third, Argument<TFourth> fourth, Argument<TFifth> fifth, Argument<TSixth> sixth, Func<TState, TFirst, TSecond, TThird, TFourth, TFifth, TSixth, Task> take)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(take);
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        ArgumentNullException.ThrowIfNull(third);
        ArgumentNullException.ThrowIfNull(fourth);
        ArgumentNullException.ThrowIfNull(fifth);
        ArgumentNullException.ThrowIfNull(sixth);
        return Adding(new StepName(name), [first.Drawer(typeof(TState)), second.Drawer(typeof(TState)), third.Drawer(typeof(TState)), fourth.Drawer(typeof(TState)), fifth.Drawer(typeof(TState)), sixth.Drawer(typeof(TState))], values => state => Awaiting.Run(() => take(state, values.At<TFirst>(0), values.At<TSecond>(1), values.At<TThird>(2), values.At<TFourth>(3), values.At<TFifth>(4), values.At<TSixth>(5))));
    }
}
