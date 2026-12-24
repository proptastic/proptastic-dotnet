using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Proptastic;

/// <summary>The characters strings lean to, where bugs live, in the order every edition keeps them.</summary>
internal static class StringEdges
{
    /// <summary>Single characters a string draws one try in four, as a character's edges.</summary>
    internal static readonly Rune[] Singles = Runes(
        // where escapes and separators live
        "\\", "|", "\"", "'", "/", ",", ";", "%", "&", "<", ">",
        // whitespace other than the space, which ASCII already has
        "\t", "\n", "\r", "\u000b", "\u000c", "\u0085", "\u00a0", "\u1680", "\u2000", "\u200b",
        "\u2028", "\u2029", "\u3000", "\ufeff",
        // the ends of ASCII and Latin-1
        "\u0000", "\u001f", "\u007f", "\u0080", "\u009f", "\u00ff",
        // past the Basic Multilingual Plane, and the last characters inside it
        "\U00010000", "\U0001f600", "\U0001f468", "\U0010ffff", "\ufffd", "\uffff",
        // combining marks and joiners, which attach to the character before them
        "\u0301", "\u0308", "\u0327", "\u20dd", "\u200c", "\u200d", "\ufe0f",
        // bidi controls and right-to-left letters
        "\u202e", "\u202d", "\u200f", "\u2066", "\u05d0", "\u0627",
        // letters whose case mapping changes their length or crosses scripts (decision 143)
        "ß", "İ", "ı", "Σ", "ς", "\u212a", "ſ", "ﬁ", "ǅ",
        // what regular expressions and templates read as syntax (decision 144)
        "$", "{", "}", "(", ")", "[", "]", ".", "*", "+", "?", "^", "`",
        // digits other than ASCII's (decision 147)
        "٠", "١", "٢", "٣", "٤", "٥", "٦", "٧", "٨", "٩", "०", "０", "１", "²",
        // what a spreadsheet reads as a formula, besides `+` (decision 152)
        "=", "-", "@", "＝",
        // characters that look like others, or fold to them (decision 156)
        "ᴮ", "Ａ", "ℌ", "а", "Α");

    /// <summary>What a spreadsheet reads as the start of a formula (decision 152).</summary>
    internal static readonly Rune[] FormulaTriggers = Runes("=", "+", "-", "@", "＝", "\t", "\r");

    /// <summary>Where the grapheme clusters go among the single edges.</summary>
    internal const int ClustersAt = 90;

    /// <summary>Several scalars that read as one character.</summary>
    internal static readonly string[] GraphemeClusters =
    [
        "\U0001f468\u200d\U0001f469\u200d\U0001f467",
        "\U0001f1fa\U0001f1f8",
        "\U0001f44d\U0001f3fd",
        "1\ufe0f\u20e3",
    ];

    /// <summary>The ends of the high and low surrogates, edges after every other where a string draws lone surrogates (decision 163).</summary>
    internal static readonly int[] SurrogateEnds = [0xD800, 0xDBFF, 0xDC00, 0xDFFF];

    /// <summary>The contract's <c>strings.whitespace</c>.</summary>
    internal static readonly Rune[] Whitespace = Runes(
        "\t", "\n", "\u000b", "\u000c", "\r", "\u001c", "\u001d", "\u001e", "\u001f", " ", "\u0085",
        "\u00a0", "\u1680", "\u2000", "\u2001", "\u2002", "\u2003", "\u2004", "\u2005",
        "\u2006", "\u2007", "\u2008", "\u2009", "\u200a", "\u2028", "\u2029", "\u202f",
        "\u205f", "\u3000");

    /// <summary>The contract's <c>strings.lineBreaks</c>.</summary>
    internal static readonly Rune[] LineBreaks = Runes("\n", "\u000b", "\u000c", "\r", "\u0085", "\u2028", "\u2029");

    private static Rune[] Runes(params string[] scalars) => [.. scalars.Select(scalar => scalar.EnumerateRunes().Single())];
}

/// <summary>
/// Every Unicode scalar but those left out, in strings' order, leaning to the edges: what a string
/// draws a character from when it has no alphabet of its own.
/// </summary>
internal sealed class CodePoints
{
    /// <summary>How often a character is one of its edges at random.</summary>
    private const double EdgeChance = 0.25;

    /// <summary>How often a string's first character leans to a formula's trigger.</summary>
    private const double TriggerChance = 1.0 / 8;

    internal static readonly CodePoints All = new([], false);

    /// <summary>Every scalar, then the surrogates, each alone: what <c>LoneSurrogates()</c> draws from (decision 163).</summary>
    internal static readonly CodePoints WithSurrogates = new([], true);

    private readonly bool surrogates;

    private readonly List<ulong> edges;
    private readonly List<ulong> triggers;
    private readonly List<List<ulong>> inStrings;

    private CodePoints(List<ulong> skipped, bool surrogates)
    {
        Skipped = skipped;
        this.surrogates = surrogates;
        var lone = surrogates ? StringOrder.PlacesLeft(StringEdges.SurrogateEnds, skipped) : [];
        edges = [.. StringOrder.PlacesLeft(StringEdges.Singles, skipped), .. lone];
        triggers = StringOrder.PlacesLeft(StringEdges.FormulaTriggers, skipped);
        var clusters = StringEdges.GraphemeClusters
            .Select(cluster => cluster.EnumerateRunes().ToList())
            .Select(scalars => (Count: scalars.Count, Places: StringOrder.PlacesLeft(scalars, skipped)))
            .Where(cluster => cluster.Places.Count == cluster.Count)
            .Select(cluster => cluster.Places);
        inStrings = [.. Singles(StringEdges.Singles.Take(StringEdges.ClustersAt)), .. clusters,
            .. Singles(StringEdges.Singles.Skip(StringEdges.ClustersAt)), .. lone.Select(place => new List<ulong> { place })];
    }

    /// <summary>The places left out, in order.</summary>
    internal List<ulong> Skipped { get; }

    private ulong Bound => StringOrder.Bound + (surrogates ? StringOrder.SurrogateCount : 0) - (ulong)Skipped.Count;

    /// <summary>A character's code point, an edge one try in four at random.</summary>
    internal int Scalar(Source source) =>
        StringOrder.PointAt(PlaceAt(source.ChoiceOr(Bound, edges, EdgeChance)));

    /// <summary>
    /// A character of the Basic Multilingual Plane, one <see cref="char"/>, in strings' order, an
    /// edge of the plane one try in four: Java's <c>any(char.class)</c>, choice for choice.
    /// </summary>
    internal char Unit(Source source)
    {
        var last = StringOrder.PlaceOf(new Rune(0xFFFF));
        return (char)StringOrder.ScalarAt(source.ChoiceOr(last, [.. edges.Where(edge => edge <= last)], EdgeChance)).Value;
    }

    /// <summary>A character's code point by its plain choice, with no edge: what a lean writes ahead.</summary>
    internal int Plain(Source source) => StringOrder.PointAt(PlaceAt(source.Choice(Bound)));

    /// <summary>
    /// At random, one try in four, writes an edge ahead as the plain choices that draw it: a
    /// cluster's scalars each after a flag where <paramref name="flagged"/> says the string needs
    /// one, and, first in a string, a formula's trigger one try in 8 (decisions 136 and 152).
    /// </summary>
    internal void Lean(Source source, bool first, int room, System.Func<int, bool> flagged)
    {
        var fitting = inStrings.Where(edge => edge.Count <= room).ToList();
        if (source.Lean(EdgeChance, fitting.Count) is not { } picked)
        {
            return;
        }
        if (first && source.Lean(TriggerChance, triggers.Count) is { } trigger)
        {
            source.Write([triggers[trigger]]);
            return;
        }
        var places = fitting[picked];
        var choices = new List<ulong> { places[0] };
        for (var after = 1; after < places.Count; after++)
        {
            if (flagged(after))
            {
                choices.Add(1);
            }
            choices.Add(places[after]);
        }
        source.Write(choices);
    }

    /// <summary>Whether the code point <paramref name="code"/> is one of these, not left out.</summary>
    internal bool Holds(int code) => Skipped.BinarySearch(StringOrder.PlaceOf(code)) < 0;

    /// <summary>These scalars without <paramref name="leftOut"/>.</summary>
    internal CodePoints Without(IEnumerable<Rune> leftOut) =>
        new([.. Skipped.Concat(leftOut.Select(StringOrder.PlaceOf)).Distinct().Order()], surrogates);

    /// <summary>The place in strings' order of the index drawn, the left-out places stepped over.</summary>
    private ulong PlaceAt(ulong index)
    {
        var place = index;
        foreach (var left in Skipped)
        {
            if (left > place)
            {
                break;
            }
            place++;
        }
        return place;
    }

    private IEnumerable<List<ulong>> Singles(IEnumerable<Rune> scalars) =>
        StringOrder.PlacesLeft(scalars, Skipped).Select(place => new List<ulong> { place });
}
