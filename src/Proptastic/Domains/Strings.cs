using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Proptastic;

/// <summary>
/// Strings, shortest first, each character a Unicode scalar: made by <c>Strings()</c>. Each
/// character past the least is a flag then the character's place in strings' order, printable
/// ASCII first, so a counterexample shrinks toward <c>"aaa"</c>. A string's length is C#'s own,
/// UTF-16 units; the sizes count scalars, as strings draw them.
/// </summary>
public sealed class Strings : Domain<string>
{
    private readonly Spec spec;
    private readonly int least;
    private readonly double more;
    private readonly Letters letters;
    private readonly Letters solid;
    private readonly string? refusal;

    /// <summary>What a string domain was told: its lengths, alphabet, and whether it's non-blank or one line.</summary>
    internal sealed record Spec(Sizing Sizing, IReadOnlyList<Rune>? Alphabet = null, bool NonBlank = false, bool SingleLine = false);

    internal Strings(Spec spec, string? refusal)
    {
        this.spec = spec;
        var all = spec.Alphabet is { } alphabet ? Letters.FromAlphabet(alphabet) : Letters.FromAll(CodePoints.All);
        letters = spec.SingleLine ? all.Without(StringEdges.LineBreaks) : all;
        solid = letters.Without(StringEdges.Whitespace);
        least = Math.Max(spec.Sizing.Least, spec.NonBlank ? 1 : 0);
        more = (spec.Sizing with { Least = least }).More;
        this.refusal = refusal ?? spec.Sizing.Refusal;
    }

    internal override string? Refusal => refusal;

    internal override string Shape =>
        "Strings()" + spec.Sizing.Shape
        + (spec.Alphabet is { } alphabet ? $"+alphabet({string.Concat(alphabet)})" : "")
        + (spec.NonBlank ? "+nonBlank" : "") + (spec.SingleLine ? "+singleLine" : "");

    /// <summary>In a string's span, its characters, each in an element's span from its flag.</summary>
    /// <param name="source">The try's choices.</param>
    /// <returns>The string.</returns>
    public override string Draw(Source source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var span = source.Open(Label.String);
        var text = new StringBuilder();
        foreach (var scalar in Scalars(source))
        {
            text.Append(scalar.ToString());
        }
        source.Close(span);
        return text.ToString();
    }

    /// <summary>Exactly <paramref name="count"/> characters.</summary>
    /// <param name="count">The length.</param>
    /// <returns>The strings.</returns>
    public Strings OfLength(int count) => Lengths(count, count, $"OfLength({count})");

    /// <summary>From <paramref name="atLeast"/> to <paramref name="atMost"/> characters, either left out.</summary>
    /// <param name="atLeast">The least length.</param>
    /// <param name="atMost">The most length.</param>
    /// <returns>The strings.</returns>
    public Strings OfLength(int? atLeast = null, int? atMost = null) =>
        Lengths(atLeast, atMost, Sizing.Written(atLeast, atMost).Replace("OfSize", "OfLength", StringComparison.Ordinal));

    /// <summary>At least one character.</summary>
    /// <returns>The strings.</returns>
    public Strings NonEmpty() => Respecified(spec with { Sizing = spec.Sizing.NonEmpty() });

    /// <summary>About <paramref name="average"/> characters on average, within the bounds.</summary>
    /// <param name="average">The average length.</param>
    /// <returns>The strings.</returns>
    public Strings AverageLength(double average) => Respecified(spec with { Sizing = spec.Sizing.Averaging(average) });

    /// <summary>The characters of <paramref name="alphabets"/> only, each as likely, the first the simplest (decision 96).</summary>
    /// <param name="alphabets">The alphabets, one after another.</param>
    /// <returns>The strings.</returns>
    public Strings From(params string[] alphabets)
    {
        ArgumentNullException.ThrowIfNull(alphabets);
        List<Rune> alphabet = [.. alphabets.SelectMany(each => each.EnumerateRunes())];
        return alphabet.Count == 0
            ? new Strings(spec, refusal ?? "proptastic: From() needs at least one character.")
            : Respecified(spec with { Alphabet = alphabet });
    }

    /// <summary>Strings with at least one character outside <c>strings.whitespace</c>, built so, never filtered (decision 96).</summary>
    /// <returns>The strings.</returns>
    public Strings NonBlank() => Respecified(spec with { NonBlank = true });

    /// <summary>Strings with no line break, left out by index, never filtered (decision 96).</summary>
    /// <returns>The strings.</returns>
    public Strings SingleLine() => Respecified(spec with { SingleLine = true });

    private Strings Lengths(int? lower, int? upper, string written) =>
        Respecified(spec with { Sizing = spec.Sizing.Of(lower, upper, written) });

    /// <summary>The characters: the least, then one more for each flag that comes up, to the most.</summary>
    private List<Rune> Scalars(Source source)
    {
        var text = new List<Rune>();
        var blank = true;
        while (true)
        {
            var flag = source.Mark;
            if (!(text.Count < least || (text.Count < spec.Sizing.Most && source.Flag(more))))
            {
                break;
            }
            var scalar = Character(source, flag, text.Count);
            blank = blank && StringEdges.Whitespace.Contains(scalar);
            text.Add(scalar);
        }
        if (spec.NonBlank && blank)
        {
            text[(int)source.Choice((ulong)(text.Count - 1))] = solid.Draw(source);
        }
        if (source.Hint is { } hint && CaseSwapped(text, hint) is { } swapped)
        {
            source.TookHint();
            return swapped;
        }
        return text;
    }

    /// <summary>
    /// <paramref name="text"/> with one letter's case swapped, where a law's near draw hints
    /// (decision 171): of its letters in the contract's table whose other case this domain draws,
    /// counted from the start, the one at <paramref name="hint"/> mod their count. Null where
    /// there's no such letter.
    /// </summary>
    internal List<Rune>? CaseSwapped(List<Rune> text, ulong hint)
    {
        List<(int At, Rune Other)> swaps = [.. text
            .Select((scalar, at) => (At: at, Other: CasePairs.OtherCase(scalar)))
            .Where(each => each.Other is { } other && letters.Holds(other))
            .Select(each => (each.At, each.Other!.Value))];
        if (swaps.Count == 0)
        {
            return null;
        }
        var (place, swapped) = swaps[(int)(hint % (ulong)swaps.Count)];
        List<Rune> changed = [.. text];
        changed[place] = swapped;
        return changed;
    }

    /// <summary>One character, in an element's span from its flag, a lean written ahead first where it draws from every scalar.</summary>
    private Rune Character(Source source, int flag, int at)
    {
        if (letters.All is { } all)
        {
            all.Lean(source, at == 0, spec.Sizing.Most - at, after => at + after >= least);
        }
        var element = source.Open(Label.Element, flag);
        var scalar = letters.All is { } plain ? plain.Plain(source) : letters.Draw(source);
        source.Close(element);
        return scalar;
    }

    private Strings Respecified(Spec changed)
    {
        var domain = new Strings(changed, refusal);
        return domain.NothingToDraw is { } none ? new Strings(spec, refusal ?? none) : domain;
    }

    private string? NothingToDraw =>
        (spec.NonBlank && spec.Sizing.Most < 1)
            ? "proptastic: NonBlank() needs room for a character: a longest length of 1 or more."
            : (spec.NonBlank && solid.IsEmpty)
                ? "proptastic: NonBlank() needs a character that isn't whitespace in the alphabet."
                : letters.IsEmpty ? "proptastic: SingleLine() leaves no characters: the alphabet is only line breaks." : null;
}

/// <summary>What a string draws its characters from: an alphabet of its own, or every scalar.</summary>
internal sealed class Letters
{
    private readonly IReadOnlyList<Rune>? alphabet;

    private Letters(IReadOnlyList<Rune>? alphabet, CodePoints? all)
    {
        this.alphabet = alphabet;
        All = all;
    }

    /// <summary>Every scalar but those left out, where the string has no alphabet of its own.</summary>
    internal CodePoints? All { get; }

    internal static Letters FromAlphabet(IReadOnlyList<Rune> alphabet) => new(alphabet, null);

    internal static Letters FromAll(CodePoints all) => new(null, all);

    internal Letters Without(IReadOnlyList<Rune> leftOut) =>
        All is { } all ? FromAll(all.Without(leftOut)) : FromAlphabet([.. alphabet!.Where(scalar => !leftOut.Contains(scalar))]);

    internal bool IsEmpty => alphabet is { Count: 0 };

    /// <summary>Whether <paramref name="scalar"/> is one of these: in the alphabet, or not left out.</summary>
    internal bool Holds(Rune scalar) => All is { } all ? all.Holds(scalar) : alphabet!.Contains(scalar);

    /// <summary>A character: from the alphabet, each as likely, or any scalar, leaning to the edges.</summary>
    internal Rune Draw(Source source) =>
        All is { } all ? all.Scalar(source) : alphabet![(int)source.Even((ulong)(alphabet.Count - 1))];
}
