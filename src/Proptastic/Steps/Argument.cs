using System;
using System.Diagnostics.CodeAnalysis;
using Proptastic.Stateful;

namespace Proptastic;

/// <summary>
/// What one of a step's arguments is drawn from, in each place of <c>.Step</c>: any domain; the
/// <see cref="Handles{T}"/> earlier steps kept, <c>.Step("deposit", accounts, Amounts(), …)</c>; or
/// a domain the state gives, <c>FromState((Purse purse) =&gt; …)</c>. Handles and
/// <c>FromState</c> draw from what the run has done, so steps that take one are drawn as the run
/// takes them. Only proptastic's own types are arguments.
/// </summary>
/// <typeparam name="T">What the step takes.</typeparam>
// Argument is the vocabulary's word in every edition, a type a step's argument is, as Domain is:
// an I before it would be a word of C#'s own the other editions don't share.
[SuppressMessage("Naming", "CA1715", Justification = "The vocabulary's word")]
public interface Argument<out T>
{
    /// <summary>How the argument is drawn for steps over a state of type <paramref name="state"/>.</summary>
    internal Drawer Drawer(Type state);
}

/// <summary>How one of a step's arguments is drawn, and taken, whatever its type.</summary>
/// <param name="Draw">What one draw holds, which a failure shows and pins: a value, or the handle drawn.</param>
/// <param name="Resolve">
/// The value the step takes for what was drawn, from the pool of the step being taken; it throws
/// <see cref="NotLive"/> when a handle isn't, so the step is skipped.
/// </param>
/// <param name="Takes">The type a pin gives in its place, as a pin that gives another is told.</param>
/// <param name="Gives">Whether a pin's argument is of the type drawn in this place.</param>
internal sealed record Drawer(
    Func<Source, StepDrawing?, object?> Draw,
    Func<object?, object?> Resolve,
    string Takes,
    Func<object?, bool> Gives)
{
    /// <summary>Whether it draws from what the run has done, so the steps are drawn as the run takes them.</summary>
    internal bool AsItGoes { get; init; }

    /// <summary>Why it can't be drawn: a mistake made building it.</summary>
    internal string? Refusal { get; init; }
}

/// <summary>What a step drawn as the run takes it draws from: the state as the run reached the step, and the handles the run kept.</summary>
internal sealed record StepDrawing(object? State, Pool Pool)
{
    [ThreadStatic]
    private static StepDrawing? current;

    /// <summary>What the step being drawn on this thread draws from, while a domain draws it whole, as F#'s steps as values are: null when none is.</summary>
    internal static StepDrawing? Current => current;

    /// <summary>What <paramref name="draw"/> draws, with <paramref name="drawing"/> the <see cref="Current"/> while it does.</summary>
    internal static object? While(StepDrawing? drawing, Func<object?> draw)
    {
        var before = current;
        current = drawing;
        try
        {
            return draw();
        }
        finally
        {
            current = before;
        }
    }
}

/// <summary>A domain is a step's argument: what it draws is what the step takes, whatever the state.</summary>
public abstract partial class Domain<T> : Argument<T>
{
    Drawer Argument<T>.Drawer(Type state) =>
        new(
            (source, _) => source.Draw(this),
            drawn => drawn,
            Types.Named(typeof(T)),
            given => given is T || (given is null && default(T) is null));
}
