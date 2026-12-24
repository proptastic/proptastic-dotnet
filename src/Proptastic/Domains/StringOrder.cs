using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Proptastic;

/// <summary>
/// The order strings draw characters in, as Unicode scalars: printable ASCII first, in the
/// contract's <c>PRINTABLE_ASCII</c> order, then the controls, then the rest by code point, the
/// surrogates left out. A character's choice is its place in this order.
/// </summary>
internal static class StringOrder
{
    /// <summary>Printable ASCII in strings' order: letters, digits, the space, then the rest.</summary>
    internal const string PrintableAscii =
        "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789 !\"#$%&'()*+,-./:;<=>?@[\\]^_`{|}~";

    /// <summary>How many characters come before any past printable ASCII.</summary>
    internal const ulong Everyday = 95;

    /// <summary>The controls U+0000 to U+001F and U+007F, which follow printable ASCII.</summary>
    private const ulong Controls = 33;

    private const uint Surrogates = 0x800;

    private const uint Surrogate = 0xD800;

    /// <summary>The largest choice a character takes: every scalar but the surrogates, counted from 0.</summary>
    internal const ulong Bound = Everyday + Controls + (0x11_0000 - 128 - Surrogates) - 1;

    /// <summary>The scalar at <paramref name="index"/> in strings' order.</summary>
    internal static Rune ScalarAt(ulong index)
    {
        if (index < Everyday)
        {
            return new Rune(PrintableAscii[(int)index]);
        }
        var past = index - Everyday;
        if (past < Controls)
        {
            return new Rune(past < 32 ? (int)past : 0x7F);
        }
        var above = 128 + (uint)(past - Controls);
        return Rune.TryCreate(above >= Surrogate ? above + Surrogates : above, out var rune) ? rune : new Rune('a');
    }

    /// <summary>The surrogates, U+D800 to U+DFFF in order, which <c>LoneSurrogates()</c> adds after every scalar (decision 163).</summary>
    internal const ulong SurrogateCount = Surrogates;

    /// <summary>
    /// The code point at <paramref name="index"/> in strings' order, which past every scalar goes
    /// on to the surrogates, for a string that draws lone ones.
    /// </summary>
    internal static int PointAt(ulong index) =>
        index > Bound ? (int)(Surrogate + (index - Bound - 1)) : ScalarAt(index).Value;

    /// <summary>The place of <paramref name="scalar"/> in strings' order.</summary>
    internal static ulong PlaceOf(Rune scalar) => PlaceOf(scalar.Value);

    /// <summary>The place of the code point <paramref name="code"/> in strings' order, a surrogate's past every scalar's.</summary>
    internal static ulong PlaceOf(int code)
    {
        var point = (uint)code;
        if (point is >= Surrogate and < Surrogate + Surrogates)
        {
            return Bound + 1 + (point - Surrogate);
        }
        var ascii = point < 128 ? PrintableAscii.IndexOf((char)point, System.StringComparison.Ordinal) : -1;
        if (ascii >= 0)
        {
            return (ulong)ascii;
        }
        if (point <= 0x1F)
        {
            return Everyday + point;
        }
        var above = point >= Surrogate + Surrogates ? point - Surrogates : point;
        return Everyday + Controls + above - 128;
    }

    /// <summary>The places of <paramref name="scalars"/> once the places <paramref name="skipped"/> are left out.</summary>
    internal static List<ulong> PlacesLeft(IEnumerable<Rune> scalars, IReadOnlyList<ulong> skipped) =>
        PlacesLeft(scalars.Select(scalar => scalar.Value), skipped);

    /// <summary>The places of the code points <paramref name="points"/> once the places <paramref name="skipped"/> are left out.</summary>
    internal static List<ulong> PlacesLeft(IEnumerable<int> points, IReadOnlyList<ulong> skipped) =>
        [.. points.Select(PlaceOf).Select(place => LeftPlace(place, skipped)).OfType<ulong>()];

    private static ulong? LeftPlace(ulong place, IReadOnlyList<ulong> skipped)
    {
        var before = skipped.Count(left => left < place);
        var through = skipped.Count(left => left <= place);
        return before == through ? place - (ulong)before : null;
    }
}
