using System;
using Proptastic.Stateful;

namespace Proptastic;

public static partial class Properties
{
    /// <summary>
    /// A step's argument drawn from the domain <paramref name="domain"/> gives for the state, as it
    /// is when the run reaches the step, so every value drawn is one the step can take:
    /// <c>.Step("spend", FromState((Purse purse) =&gt; Integers&lt;long&gt;().AtLeast(1).AtMost(purse.Cents)), (purse, cents) =&gt; …)</c>.
    /// The step's precondition is checked first, and a step it skips draws nothing, so the domain
    /// can rely on it. The lambda names the state's type, as <c>.Step</c> can't tell C# what it
    /// is. The domain sees the state, not the step's other arguments: a value that depends on
    /// another is one argument, drawn with <c>FlatMap</c>. Its choices are the domain's own, so it
    /// shrinks as any draw, and a pin gives the value, taken as written. A domain with no values
    /// fails the step. On threads, the domain sees the state the first steps left.
    /// </summary>
    /// <example>
    /// <code>
    /// public sealed class Purse
    /// {
    ///     public long Cents { get; set; } = 100;
    /// }
    ///
    /// var purse = Steps(() => new Purse())
    ///     .Step("spend",
    ///         FromState((Purse held) => Integers&lt;long>().AtLeast(0).AtMost(held.Cents)),
    ///         (held, cents) => held.Cents -= cents)
    ///     .Invariant("never below zero", held => held.Cents >= 0);
    /// ForAll(purse).Check();
    /// </code>
    /// </example>
    public static Argument<T> FromState<TState, T>(Func<TState, Domain<T>> domain) => new FromState<TState, T>(domain);
}

/// <summary>A step's argument drawn from a domain the state gives, made by <c>FromState</c>.</summary>
internal sealed class FromState<TState, T>(Func<TState, Domain<T>> domain) : Argument<T>
{
    Drawer Argument<T>.Drawer(Type state) =>
        new(Drawn, Resolved, Types.Named(typeof(T)), given => given is T || (given is null && default(T) is null))
        {
            AsItGoes = true,
            Refusal = state == typeof(TState)
                ? null
                : $"FromState takes the steps' state, {Types.Named(state)}, and this one takes {Types.Named(typeof(TState))}",
        };

    /// <summary>A value of the domain the state gives; where it has no values, what says so, as the step then fails.</summary>
    private object? Drawn(Source source, StepDrawing? drawing)
    {
        if (drawing?.State is not TState state)
        {
            return null;
        }
        var given = domain(state);
        return given.Refusal is { } reason ? new Empty(reason) : source.Draw(given);
    }

    /// <summary>What the step takes for <paramref name="drawn"/>; it throws what the domain said where it had no values.</summary>
    private static object? Resolved(object? drawn) => drawn is Empty empty ? throw empty : drawn;
}
