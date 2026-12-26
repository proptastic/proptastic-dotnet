using System;
using Proptastic.Stateful;

namespace Proptastic;

// Each of .Step's arities: one Argument per argument, each of its own type, which params would
// lose: the fluent vocabulary's typed arities, the exception to the four parameters (AGENTS.md, 16).
public sealed partial record Steps<TState>
{
    /// <summary>
    /// A step named <paramref name="name"/> with nothing to draw, taken by <paramref name="take"/>
    /// on the state: <c>.Step("clear", purse =&gt; …)</c>. A step whose assertion fails fails,
    /// <c>step 3 failed: clear()</c>; one that throws anything else, <c>step 3 threw: clear()</c>.
    /// </summary>
    /// <example>
    /// <code>
    /// var counter = Steps(() => new int[1])
    ///     .Step("add", count => count[0]++)
    ///     .Invariant("never below zero", count => count[0] >= 0);
    /// ForAll(counter).Check();
    /// </code>
    /// </example>
    public Steps<TState> Step(string name, Action<TState> take)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(take);
        return Adding(new StepName(name), [], values => state => take(state));
    }

    /// <summary>
    /// A step named <paramref name="name"/>, its argument drawn from <paramref name="first"/>, and
    /// taken by <paramref name="take"/> on the state: <c>.Step("pay", Cents(), (purse, cents) =&gt; …)</c>.
    /// The argument is an <see cref="Argument{T}"/>: a domain, the <see cref="Handles{T}"/>
    /// earlier steps kept, or <c>FromState(…)</c>. A step whose assertion fails fails,
    /// <c>step 3 failed: pay(1)</c>; one that throws anything else, <c>step 3 threw: pay(1)</c>;
    /// one whose handle isn't live is skipped.
    /// </summary>
    public Steps<TState> Step<TFirst>(string name, Argument<TFirst> first, Action<TState, TFirst> take)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(take);
        ArgumentNullException.ThrowIfNull(first);
        return Adding(new StepName(name), [first.Drawer(typeof(TState))], values => state => take(state, values.At<TFirst>(0)));
    }

    /// <summary>A step of two arguments, as the step of one.</summary>
    public Steps<TState> Step<TFirst, TSecond>(string name, Argument<TFirst> first, Argument<TSecond> second, Action<TState, TFirst, TSecond> take)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(take);
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        return Adding(new StepName(name), [first.Drawer(typeof(TState)), second.Drawer(typeof(TState))], values => state => take(state, values.At<TFirst>(0), values.At<TSecond>(1)));
    }

    /// <summary>A step of three arguments, as the step of one.</summary>
    public Steps<TState> Step<TFirst, TSecond, TThird>(string name, Argument<TFirst> first, Argument<TSecond> second, Argument<TThird> third, Action<TState, TFirst, TSecond, TThird> take)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(take);
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        ArgumentNullException.ThrowIfNull(third);
        return Adding(new StepName(name), [first.Drawer(typeof(TState)), second.Drawer(typeof(TState)), third.Drawer(typeof(TState))], values => state => take(state, values.At<TFirst>(0), values.At<TSecond>(1), values.At<TThird>(2)));
    }

    /// <summary>A step of four arguments, as the step of one.</summary>
    public Steps<TState> Step<TFirst, TSecond, TThird, TFourth>(string name, Argument<TFirst> first, Argument<TSecond> second, Argument<TThird> third, Argument<TFourth> fourth, Action<TState, TFirst, TSecond, TThird, TFourth> take)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(take);
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        ArgumentNullException.ThrowIfNull(third);
        ArgumentNullException.ThrowIfNull(fourth);
        return Adding(new StepName(name), [first.Drawer(typeof(TState)), second.Drawer(typeof(TState)), third.Drawer(typeof(TState)), fourth.Drawer(typeof(TState))], values => state => take(state, values.At<TFirst>(0), values.At<TSecond>(1), values.At<TThird>(2), values.At<TFourth>(3)));
    }

    /// <summary>A step of five arguments, as the step of one.</summary>
    // One argument per draw, each its own type: the typed arities' exception (AGENTS.md, 16).
    public Steps<TState> Step<TFirst, TSecond, TThird, TFourth, TFifth>(string name, Argument<TFirst> first, Argument<TSecond> second, Argument<TThird> third, Argument<TFourth> fourth, Argument<TFifth> fifth, Action<TState, TFirst, TSecond, TThird, TFourth, TFifth> take)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(take);
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        ArgumentNullException.ThrowIfNull(third);
        ArgumentNullException.ThrowIfNull(fourth);
        ArgumentNullException.ThrowIfNull(fifth);
        return Adding(new StepName(name), [first.Drawer(typeof(TState)), second.Drawer(typeof(TState)), third.Drawer(typeof(TState)), fourth.Drawer(typeof(TState)), fifth.Drawer(typeof(TState))], values => state => take(state, values.At<TFirst>(0), values.At<TSecond>(1), values.At<TThird>(2), values.At<TFourth>(3), values.At<TFifth>(4)));
    }

    /// <summary>A step of six arguments, as the step of one.</summary>
    // One argument per draw, each its own type: the typed arities' exception (AGENTS.md, 16).
    public Steps<TState> Step<TFirst, TSecond, TThird, TFourth, TFifth, TSixth>(string name, Argument<TFirst> first, Argument<TSecond> second, Argument<TThird> third, Argument<TFourth> fourth, Argument<TFifth> fifth, Argument<TSixth> sixth, Action<TState, TFirst, TSecond, TThird, TFourth, TFifth, TSixth> take)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(take);
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        ArgumentNullException.ThrowIfNull(third);
        ArgumentNullException.ThrowIfNull(fourth);
        ArgumentNullException.ThrowIfNull(fifth);
        ArgumentNullException.ThrowIfNull(sixth);
        return Adding(new StepName(name), [first.Drawer(typeof(TState)), second.Drawer(typeof(TState)), third.Drawer(typeof(TState)), fourth.Drawer(typeof(TState)), fifth.Drawer(typeof(TState)), sixth.Drawer(typeof(TState))], values => state => take(state, values.At<TFirst>(0), values.At<TSecond>(1), values.At<TThird>(2), values.At<TFourth>(3), values.At<TFifth>(4), values.At<TSixth>(5)));
    }
}
