using System;
using System.ComponentModel;
using Proptastic.Stateful;

namespace Proptastic;

// Each arity of a step a step builder wrote: one Argument per argument, each of its own type, which
// params would lose: the fluent vocabulary's typed arities, the exception to the four parameters
// (AGENTS.md, 16).
public sealed partial record Steps<TState>
{
    /// <summary>
    /// The step <paramref name="name"/>, taken by <paramref name="take"/>, as <c>.Step</c> adds it,
    /// but pinned as a call of its pin method in <paramref name="owner"/>, the type a step builder
    /// wrote, <c>Deposit("alice", 1L)</c>: what each typed method a <c>[StepBuilder]</c> writes
    /// adds. Made for the code the step builder writes, so it may change in any release.
    /// </summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public Steps<TState> Built(string name, string owner, Action<TState> take)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(take);
        return Adding(new StepName(name, Owner: owner), [], values => state => take(state));
    }

    /// <summary>A step of one argument a step builder wrote, as the step of none. Made for the code the step builder writes.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public Steps<TState> Built<TFirst>(string name, string owner, Argument<TFirst> first, Action<TState, TFirst> take)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(take);
        ArgumentNullException.ThrowIfNull(first);
        return Adding(new StepName(name, Owner: owner), [first.Drawer(typeof(TState))], values => state => take(state, values.At<TFirst>(0)));
    }

    /// <summary>A step of two arguments a step builder wrote, as the step of none. Made for the code the step builder writes.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public Steps<TState> Built<TFirst, TSecond>(string name, string owner, Argument<TFirst> first, Argument<TSecond> second, Action<TState, TFirst, TSecond> take)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(take);
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        return Adding(new StepName(name, Owner: owner), [first.Drawer(typeof(TState)), second.Drawer(typeof(TState))], values => state => take(state, values.At<TFirst>(0), values.At<TSecond>(1)));
    }

    /// <summary>A step of three arguments a step builder wrote, as the step of none. Made for the code the step builder writes.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public Steps<TState> Built<TFirst, TSecond, TThird>(string name, string owner, Argument<TFirst> first, Argument<TSecond> second, Argument<TThird> third, Action<TState, TFirst, TSecond, TThird> take)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(take);
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        ArgumentNullException.ThrowIfNull(third);
        return Adding(new StepName(name, Owner: owner), [first.Drawer(typeof(TState)), second.Drawer(typeof(TState)), third.Drawer(typeof(TState))], values => state => take(state, values.At<TFirst>(0), values.At<TSecond>(1), values.At<TThird>(2)));
    }

    /// <summary>A step of four arguments a step builder wrote, as the step of none. Made for the code the step builder writes.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public Steps<TState> Built<TFirst, TSecond, TThird, TFourth>(string name, string owner, Argument<TFirst> first, Argument<TSecond> second, Argument<TThird> third, Argument<TFourth> fourth, Action<TState, TFirst, TSecond, TThird, TFourth> take)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(take);
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        ArgumentNullException.ThrowIfNull(third);
        ArgumentNullException.ThrowIfNull(fourth);
        return Adding(new StepName(name, Owner: owner), [first.Drawer(typeof(TState)), second.Drawer(typeof(TState)), third.Drawer(typeof(TState)), fourth.Drawer(typeof(TState))], values => state => take(state, values.At<TFirst>(0), values.At<TSecond>(1), values.At<TThird>(2), values.At<TFourth>(3)));
    }

    /// <summary>A step of five arguments a step builder wrote, as the step of none. Made for the code the step builder writes.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public Steps<TState> Built<TFirst, TSecond, TThird, TFourth, TFifth>(string name, string owner, Argument<TFirst> first, Argument<TSecond> second, Argument<TThird> third, Argument<TFourth> fourth, Argument<TFifth> fifth, Action<TState, TFirst, TSecond, TThird, TFourth, TFifth> take)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(take);
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        ArgumentNullException.ThrowIfNull(third);
        ArgumentNullException.ThrowIfNull(fourth);
        ArgumentNullException.ThrowIfNull(fifth);
        return Adding(new StepName(name, Owner: owner), [first.Drawer(typeof(TState)), second.Drawer(typeof(TState)), third.Drawer(typeof(TState)), fourth.Drawer(typeof(TState)), fifth.Drawer(typeof(TState))], values => state => take(state, values.At<TFirst>(0), values.At<TSecond>(1), values.At<TThird>(2), values.At<TFourth>(3), values.At<TFifth>(4)));
    }

    /// <summary>A step of six arguments a step builder wrote, as the step of none. Made for the code the step builder writes.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public Steps<TState> Built<TFirst, TSecond, TThird, TFourth, TFifth, TSixth>(string name, string owner, Argument<TFirst> first, Argument<TSecond> second, Argument<TThird> third, Argument<TFourth> fourth, Argument<TFifth> fifth, Argument<TSixth> sixth, Action<TState, TFirst, TSecond, TThird, TFourth, TFifth, TSixth> take)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(take);
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        ArgumentNullException.ThrowIfNull(third);
        ArgumentNullException.ThrowIfNull(fourth);
        ArgumentNullException.ThrowIfNull(fifth);
        ArgumentNullException.ThrowIfNull(sixth);
        return Adding(new StepName(name, Owner: owner), [first.Drawer(typeof(TState)), second.Drawer(typeof(TState)), third.Drawer(typeof(TState)), fourth.Drawer(typeof(TState)), fifth.Drawer(typeof(TState)), sixth.Drawer(typeof(TState))], values => state => take(state, values.At<TFirst>(0), values.At<TSecond>(1), values.At<TThird>(2), values.At<TFourth>(3), values.At<TFifth>(4), values.At<TSixth>(5)));
    }
}
