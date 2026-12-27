using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Proptastic.Report;

namespace Proptastic;

/// <summary>
/// Strings, shortest first, each character a Unicode scalar: made by <c>Strings()</c>. Each
/// character past the least is a flag then the character's place in strings' order, printable
/// ASCII first, so a counterexample shrinks toward <c>"aaa"</c>. A string's length is C#'s own,
/// UTF-16 units; the sizes count scalars, as strings draw them.
/// </summary>
public sealed class Strings : Domain<string>, Search.IFitting
{
    private readonly Spec spec;
    private readonly int least;
    private readonly double more;
    private readonly Repertoire letters;
    private readonly Repertoire solid;
    private readonly string? refusal;

    /// <summary>What a string domain was told: its lengths, alphabet, and whether it's non-blank or one line.</summary>
    internal sealed record Spec(Sizing Sizing, IReadOnlyList<Rune>? Alphabet = null, bool NonBlank = false, bool SingleLine = false, bool LoneSurrogates = false);

    internal Strings(Spec spec, string? refusal)
    {
        this.spec = spec;
        var all = spec.Alphabet is { } alphabet ? Repertoire.FromAlphabet(alphabet) : Repertoire.FromAll(spec.LoneSurrogates ? CodePoints.WithSurrogates : CodePoints.All);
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
        + (spec.NonBlank ? "+nonBlank" : "") + (spec.SingleLine ? "+singleLine" : "") + (spec.LoneSurrogates ? "+loneSurrogates" : "");

    /// <summary>In a string's span, its characters, each in an element's span from its flag.</summary>
    /// <param name="source">The try's choices.</param>
    /// <returns>The string.</returns>
    public override string Draw(Source source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var depth = source.Sizing();
        var span = source.Open(Label.String);
        var text = new StringBuilder();
        var points = Scalars(source);
        foreach (var point in points)
        {
            text.Append(point is >= 0xD800 and <= 0xDFFF ? ((char)point).ToString() : char.ConvertFromUtf32(point));
        }
        source.Close(span);
        source.Sized(depth, Label.String, points.Count);
        return text.ToString();
    }

    /// <summary>
    /// The choices that draw <paramref name="text"/>, for a search that saw it compared with:
    /// a flag past the least length and the character's choice for each, then a
    /// flag that ends it below the most; null where this domain can't draw it.
    /// </summary>
    IReadOnlyList<ulong>? Search.IFitting.Fitted(string text)
    {
        var scalars = text.EnumerateRunes().ToList();
        if (scalars.Count < least || scalars.Count > spec.Sizing.Most
            || (spec.NonBlank && scalars.All(StringEdges.Whitespace.Contains)))
        {
            return null;
        }
        if (CharactersChoices(scalars) is not { } choices)
        {
            return null;
        }
        if (scalars.Count < spec.Sizing.Most)
        {
            choices.Add(0);
        }
        return choices;
    }

    /// <summary>Each character's choice, each past the least length after a flag; null where one can't be drawn.</summary>
    private List<ulong>? CharactersChoices(List<Rune> scalars)
    {
        var choices = new List<ulong>();
        for (var at = 0; at < scalars.Count; at++)
        {
            if (letters.ChoiceOf(scalars[at]) is not { } choice)
            {
                return null;
            }
            if (at >= least)
            {
                choices.Add(1);
            }
            choices.Add(choice);
        }
        return choices;
    }

    /// <summary>A string's domain fits no number.</summary>
    IReadOnlyList<ulong>? Search.IFitting.Fitted(long number) => null;

    /// <summary>Exactly <paramref name="count"/> characters.</summary>
    /// <param name="count">The length.</param>
    /// <returns>The strings.</returns>
    /// <example>
    /// <code>
    /// ForAll(Strings().From(Digits).OfLength(4))
    ///     .Check(pin => Assert.Equal(4, pin.Length));
    /// </code>
    /// </example>
    public Strings OfLength(int count) => Lengths(count, count, $"OfLength({count})");

    /// <summary>
    /// From <paramref name="atLeast"/> to <paramref name="atMost"/> characters, either left out:
    /// <c>OfLength(atLeast: 1, atMost: 8)</c>, the same as <c>OfLength(AtLeast(1), AtMost(8))</c>.
    /// </summary>
    /// <param name="atLeast">The least length.</param>
    /// <param name="atMost">The most length.</param>
    /// <returns>The strings.</returns>
    public Strings OfLength(int? atLeast = null, int? atMost = null) =>
        Lengths(atLeast, atMost, Sizing.Written(atLeast, atMost).Replace("OfSize", "OfLength", StringComparison.Ordinal));

    /// <summary>
    /// Within <paramref name="bound"/>: <c>OfLength(AtLeast(1))</c> or <c>OfLength(AtMost(8))</c>,
    /// the same as <c>OfLength(atLeast: 1)</c> or <c>OfLength(atMost: 8)</c>.
    /// </summary>
    /// <param name="bound">The least or the most length.</param>
    /// <returns>The strings.</returns>
    public Strings OfLength(Bound bound) => OfLength([bound]);

    /// <summary>
    /// Within both bounds: <c>OfLength(AtLeast(1), AtMost(8))</c>, the same as
    /// <c>OfLength(atLeast: 1, atMost: 8)</c>; where both say one end, the second.
    /// </summary>
    /// <param name="first">The least or the most length.</param>
    /// <param name="second">The other.</param>
    /// <returns>The strings.</returns>
    public Strings OfLength(Bound first, Bound second) => OfLength([first, second]);

    /// <summary>At least one character.</summary>
    /// <returns>The strings.</returns>
    public Strings NonEmpty() => Respecified(spec with { Sizing = spec.Sizing.NonEmpty() });

    /// <summary>About <paramref name="average"/> characters on average, within the bounds.</summary>
    /// <param name="average">The average length.</param>
    /// <returns>The strings.</returns>
    /// <example>
    /// <code>
    /// ForAll(Strings().AverageLength(50))
    ///     .Check(text => Assert.Equal(text, string.Join(' ', text.Split(' '))));
    /// </code>
    /// </example>
    public Strings AverageLength(double average) => Respecified(spec with { Sizing = spec.Sizing.Averaging(average) });

    // From, NonBlank and SingleLine are decision 96's.
    /// <summary>The characters of <paramref name="alphabets"/> only, each as likely, the first the simplest.</summary>
    /// <param name="alphabets">The alphabets, one after another.</param>
    /// <returns>The strings.</returns>
    /// <example>
    /// <code>
    /// ForAll(Strings().From(Lowercase, Digits))
    ///     .Check(text => Assert.True(text.All(char.IsAsciiLetterOrDigit)));
    /// </code>
    /// </example>
    public Strings From(params string[] alphabets)
    {
        ArgumentNullException.ThrowIfNull(alphabets);
        List<Rune> alphabet = [.. alphabets.SelectMany(each => each.EnumerateRunes())];
        return alphabet.Count == 0
            ? new Strings(spec, refusal ?? "proptastic: From() needs at least one character.")
            : Respecified(spec with { Alphabet = alphabet });
    }

    /// <summary>Strings with at least one character outside the contract's <c>strings.whitespace</c>: a string drawn all whitespace has one place drawn again from the rest, so none is filtered out.</summary>
    /// <returns>The strings.</returns>
    /// <example>
    /// <code>
    /// ForAll(Strings().NonBlank())
    ///     .Check(text => Assert.False(string.IsNullOrWhiteSpace(text)));
    /// </code>
    /// </example>
    public Strings NonBlank() => Respecified(spec with { NonBlank = true });

    /// <summary>
    /// Strings a regular expression matches in full, read as .NET reads it:
    /// <c>Strings().Matching(@"[A-Z]{3}-\d{4}")</c>. Literals and escapes, <c>.</c>, classes,
    /// the shorthands <c>\d \w \s</c> and their capitals, groups, alternation and quantifiers
    /// draw; a part that limits a match without drawing a character (a lookaround, a back
    /// reference, a boundary, a flag, a class subtraction, a Unicode property) is refused, naming
    /// it. A counterexample shrinks to the first alternative, the fewest repeats and the plainest
    /// characters: <c>"AAA-0000"</c>. Call it on <c>Strings()</c> alone, as the expression sets
    /// the length and the characters.
    /// </summary>
    /// <param name="regex">The expression.</param>
    /// <returns>The strings it matches.</returns>
    /// <example>
    /// <code>
    /// ForAll(Strings().Matching("[A-Z]{3}-[0-9]{4}"))
    ///     .Check(code => Assert.Matches("^[A-Z]{3}-[0-9]{4}$", code));
    /// </code>
    /// </example>
    public Domain<string> Matching(string regex)
    {
        ArgumentNullException.ThrowIfNull(regex);
        return spec == Properties.Strings().spec && refusal is null
            ? new Matching(regex)
            : throw new ArgumentException(Dialect.Hinted("proptastic: Matching() sets a string's length and characters itself: call it on Strings() alone."));
    }

    /// <summary>
    /// Strings that may hold half a surrogate pair alone, as a cut, a <c>char</c> loop or a lenient
    /// decoder leaves one: the 2,048 surrogates, 0xD800 to 0xDFFF, join strings' order after every
    /// other character, and 0xD800, 0xDBFF, 0xDC00 and 0xDFFF join the edges, after every other. A
    /// lone surrogate counts one toward a string's length and prints escaped, <c>\ud800</c>.
    /// <c>Strings()</c> never draws one without it. An alphabet given with <c>From</c> is drawn as it is.
    /// </summary>
    /// <returns>The strings.</returns>
    /// <example>
    /// <code>
    /// ForAll(Strings().LoneSurrogates())
    ///     .Check(text => Assert.Equal(text, new string(text.ToCharArray())));
    /// </code>
    /// </example>
    public Strings LoneSurrogates() => Respecified(spec with { LoneSurrogates = true });

    /// <summary>Strings with no line break, as the contract's <c>strings.lineBreaks</c> lists them: they're left out of the alphabet, so none is filtered out.</summary>
    /// <returns>The strings.</returns>
    /// <example>
    /// <code>
    /// ForAll(Strings().SingleLine())
    ///     .Check(line => Assert.DoesNotContain('\n', line));
    /// </code>
    /// </example>
    public Strings SingleLine() => Respecified(spec with { SingleLine = true });

    private Strings Lengths(int? lower, int? upper, string written) =>
        Respecified(spec with { Sizing = spec.Sizing.Of(lower, upper, written) });

    private Strings OfLength(Bound[] bounds)
    {
        foreach (var bound in bounds)
        {
            ArgumentNullException.ThrowIfNull(bound);
        }
        var (least, most) = Bound.Ends(bounds);
        return Respecified(spec with { Sizing = spec.Sizing.Of(least, most, Sizing.Written("OfLength", bounds), bounds: true) });
    }

    /// <summary>The characters: the least, then one more for each flag that comes up, to the most.</summary>
    private List<int> Scalars(Source source)
    {
        var text = new List<int>();
        var blank = true;
        while (true)
        {
            var flag = source.Mark;
            if (!(text.Count < least || (text.Count < spec.Sizing.Most && source.Flag(more))))
            {
                break;
            }
            var scalar = Character(source, flag, text.Count);
            blank = blank && StringEdges.Whitespace.Any(space => space.Value == scalar);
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
    internal List<int>? CaseSwapped(List<int> text, ulong hint)
    {
        List<(int At, int Other)> swaps = [.. text.SelectMany((code, at) =>
            CasePairs.OtherCase(code) is { } other && letters.Holds(other) ? [(at, other)] : Array.Empty<(int At, int Other)>())];
        if (swaps.Count == 0)
        {
            return null;
        }
        var (place, swapped) = swaps[(int)(hint % (ulong)swaps.Count)];
        List<int> changed = [.. text];
        changed[place] = swapped;
        return changed;
    }

    /// <summary>One character, in an element's span from its flag, a lean written ahead first where it draws from every scalar.</summary>
    private int Character(Source source, int flag, int at)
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
internal sealed class Repertoire
{
    // empty where it's every scalar, so only All says which it is
    private readonly IReadOnlyList<Rune> alphabet;

    private Repertoire(IReadOnlyList<Rune> alphabet, CodePoints? all)
    {
        this.alphabet = alphabet;
        All = all;
    }

    /// <summary>Every scalar but those left out, where the string has no alphabet of its own.</summary>
    internal CodePoints? All { get; }

    internal static Repertoire FromAlphabet(IReadOnlyList<Rune> alphabet) => new(alphabet, null);

    internal static Repertoire FromAll(CodePoints all) => new([], all);

    internal Repertoire Without(IReadOnlyList<Rune> leftOut) =>
        All is { } all ? FromAll(all.Without(leftOut)) : FromAlphabet([.. alphabet.Where(scalar => !leftOut.Contains(scalar))]);

    internal bool IsEmpty => All is null && alphabet.Count == 0;

    /// <summary>The choice that draws <paramref name="scalar"/> by its plain path; null where it isn't one of these.</summary>
    internal ulong? ChoiceOf(Rune scalar)
    {
        if (All is { } all)
        {
            return StringOrder.PlacesLeft([scalar], all.Skipped) is [var place] ? place : null;
        }
        var index = alphabet.ToList().IndexOf(scalar);
        return index >= 0 ? (ulong)index : null;
    }

    /// <summary>Whether the code point <paramref name="code"/> is one of these: in the alphabet, or not left out.</summary>
    internal bool Holds(int code) => All is { } all ? all.Holds(code) : alphabet.Any(scalar => scalar.Value == code);

    /// <summary>A character: from the alphabet, each as likely, or any scalar, leaning to the edges.</summary>
    internal int Draw(Source source) =>
        All is { } all ? all.Scalar(source) : alphabet[(int)source.Even((ulong)(alphabet.Count - 1))].Value;
}
