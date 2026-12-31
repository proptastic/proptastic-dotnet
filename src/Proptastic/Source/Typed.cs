using System;
using System.Collections.Generic;
using System.Linq;
using Proptastic.Choices;

namespace Proptastic;

/// <summary>
/// The choices a try drew as the shrinker sees them: each with its bound, where each draw's span
/// starts and ends, and, where a draw found an edge, the other ways to draw the same values, so a
/// counterexample is ordered by its values, not by how they were found.
/// </summary>
/// <param name="Choices">The choices, each with its bound.</param>
/// <param name="Spans">Where each draw starts and ends.</param>
/// <param name="Plain">The same values drawn with no edge, each by its domain's plain path; null where none was.</param>
/// <param name="AsEdges">The same values, each a plain path drew that is an edge drawn as that edge; null if none.</param>
internal sealed record Typed(Choice[] Choices, Spans Spans, Choice[]? Plain = null, Choice[]? AsEdges = null)
{
    /// <summary>The choices that draw the same values with no edge: these, where no draw found one.</summary>
    internal Choice[] PlainChoices => Plain ?? Choices;

    /// <summary>Whether a draw found an edge its domain's plain path also draws.</summary>
    internal bool Edged => Plain is not null;

    /// <summary>
    /// What drew each choice that is a whole-number domain's own value, by where it is; null where
    /// none is, or the choices weren't drawn by domains.
    /// </summary>
    internal IReadOnlyDictionary<int, WholeKind>? Kinds { get; init; }

    /// <summary>Where each day drawn from its place is, a time on it drawn next, in order.</summary>
    internal IReadOnlyList<int> Days { get; init; } = [];

    /// <summary>What drew the choice at <paramref name="at"/>, where a whole-number domain drew it as its own value.</summary>
    internal WholeKind? KindAt(int at) => Kinds?.GetValueOrDefault(at);
}

/// <summary>Which of two comes first.</summary>
internal enum Order
{
    Before,
    Same,
    After,
}

/// <summary>How choices are ordered, simplest first.</summary>
internal static class Simplicity
{
    /// <summary>
    /// Whether <paramref name="first"/> is simpler than <paramref name="second"/>: ordered by
    /// their plain choices, so the smallest value wins however it was found; between the same
    /// values drawn two ways, the one with no edge, then by their own choices (decisions 43 and 80).
    /// </summary>
    internal static bool Simpler(Typed first, Typed second) =>
        OrderOf(first.PlainChoices, second.PlainChoices) switch
        {
            Order.Before => true,
            Order.After => false,
            _ when first.Edged != second.Edged => second.Edged,
            _ => OrderOf(first.Choices, second.Choices) == Order.Before,
        };

    /// <summary>
    /// Whether <paramref name="first"/> comes before <paramref name="second"/>: fewer characters
    /// past printable ASCII first, then shortlex (decision 43).
    /// </summary>
    internal static Order OrderOf(IReadOnlyList<Choice> first, IReadOnlyList<Choice> second)
    {
        var (unusualFirst, unusualSecond) = (Unusual(first), Unusual(second));
        if (unusualFirst != unusualSecond)
        {
            return unusualFirst < unusualSecond ? Order.Before : Order.After;
        }
        return Shortlex(first, second);
    }

    /// <summary>
    /// Whether <paramref name="choice"/> is a character past printable ASCII, as strings draw them:
    /// a character's choice is known by its bound, and its value is its place in strings' order.
    /// </summary>
    internal static bool IsUnusual(Choice choice) =>
        choice.Bound == StringOrder.Bound && choice.Value >= StringOrder.Everyday;

    private static int Unusual(IReadOnlyList<Choice> choices) => choices.Count(IsUnusual);

    /// <summary>
    /// Whether <paramref name="first"/> comes before <paramref name="second"/>: fewer choices
    /// first, then the lower value at the first place they differ, bounds aside.
    /// </summary>
    internal static Order Shortlex(IReadOnlyList<Choice> first, IReadOnlyList<Choice> second)
    {
        if (first.Count != second.Count)
        {
            return first.Count < second.Count ? Order.Before : Order.After;
        }
        return InTurn([.. first.Select(choice => choice.Value)], [.. second.Select(choice => choice.Value)]);
    }

    /// <summary>
    /// Whether <paramref name="first"/> comes before <paramref name="second"/> by their values in
    /// turn, the lower first at the first place they differ, then the shorter where one starts the
    /// other.
    /// </summary>
    internal static Order InTurn(IReadOnlyList<ulong> first, IReadOnlyList<ulong> second)
    {
        for (var at = 0; at < Math.Min(first.Count, second.Count); at++)
        {
            if (first[at] != second[at])
            {
                return first[at] < second[at] ? Order.Before : Order.After;
            }
        }
        return first.Count.CompareTo(second.Count) switch
        {
            < 0 => Order.Before,
            > 0 => Order.After,
            _ => Order.Same,
        };
    }
}

/// <summary>The choices from <c>From</c> up to <c>To</c> drew what <c>Other</c> draws another way.</summary>
internal sealed record Form(int From, int To, Choice[] Other);

/// <summary>
/// The forms a try's draws said, in order and apart: each said replaces any inside it, as an edge
/// drawn inside another is the outer one's to say.
/// </summary>
internal sealed class Forms
{
    private readonly List<Form> forms = [];

    /// <summary>Says that the choices from <paramref name="from"/> up to <paramref name="to"/> drew what <paramref name="other"/> draws another way.</summary>
    internal void Said(int from, int to, Choice[] other)
    {
        forms.RemoveAll(inner => inner.From >= from);
        forms.Add(new Form(from, to, other));
    }

    /// <summary><paramref name="drawn"/>, each form's choices in place of the ones it replaces; null if there are no forms.</summary>
    internal Choice[]? Replaced(IReadOnlyList<Choice> drawn)
    {
        if (forms.Count == 0)
        {
            return null;
        }
        var replaced = new List<Choice>();
        var at = 0;
        foreach (var form in forms)
        {
            replaced.AddRange(drawn.Skip(at).Take(form.From - at));
            replaced.AddRange(form.Other);
            at = form.To;
        }
        replaced.AddRange(drawn.Skip(at));
        return [.. replaced];
    }
}
