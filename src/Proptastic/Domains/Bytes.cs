using System;
using System.Collections.Generic;
using System.Linq;

namespace Proptastic;

/// <summary>
/// Byte strings, <c>byte[]</c>s, shortest first: made by <c>Bytes()</c>. Each byte is from 0x00,
/// the simplest, to 0xFF; one try in 8 is an edge: empty, all zero or all 0xFF, or the invalid
/// UTF-8 a decoder must refuse, each where the size allows it. A counterexample shrinks toward the
/// empty array, each byte toward 0, and shows in hex, <c>[0xCA, 0xFE]</c>.
/// </summary>
/// <remarks>
/// It draws as <c>Lists(Integers&lt;byte&gt;())</c> draws, a flag before each byte past the least,
/// after one choice more, <c>0/0</c>, that says it's no edge.
/// </remarks>
public sealed class Bytes : Sized<byte[], Bytes>
{
    /// <summary>How often a byte string is one of its edges, at random.</summary>
    private const double EdgeChance = 1.0 / 8;

    /// <summary>The kinds of edge before the fixed ones: the least size's zero bytes, all zero, all 0xFF.</summary>
    private const int Sized = 3;

    /// <summary>
    /// The edges after the least size's zero bytes, all zero and all 0xFF: the invalid UTF-8 a
    /// decoder must refuse, in the contract's order. An overlong <c>/</c>; the surrogate U+D800
    /// encoded as if it were a character; a euro sign cut short; a continuation byte with nothing
    /// before it; the byte-order mark, valid but a character before the first to a reader that
    /// doesn't strip it; and a code point past U+10FFFF.
    /// </summary>
    private static readonly byte[][] InvalidUtf8 =
    [
        [0xC0, 0xAF],
        [0xED, 0xA0, 0x80],
        [0xE2, 0x82],
        [0x80],
        [0xEF, 0xBB, 0xBF],
        [0xF4, 0x90, 0x80, 0x80],
    ];

    private static readonly Integers<byte> Each = new Integers<byte>("Integers<Byte>()").AsPart();

    internal Bytes(Sizing sizing)
        : base(sizing)
    {
    }

    internal override string? Refusal => Sizing.Refusal;

    internal override string Shape => $"Bytes(){Sizing.Shape}";

    internal override Bytes Resized(Sizing sizing) => new(sizing);

    /// <summary>
    /// The bytes as base64 text, as RFC 4648 writes it: the standard alphabet, padded, unless
    /// <c>UrlSafe()</c> or <c>Unpadded()</c> says. Each draw is the encoding of the bytes drawn, so
    /// shrinking shrinks the bytes and the text stays canonical.
    /// </summary>
    /// <returns>The text.</returns>
    /// <example>
    /// <code>
    /// ForAll(Bytes().InBase64()).Check(text =>
    ///     Assert.Equal(text, Convert.ToBase64String(Convert.FromBase64String(text))));
    /// </code>
    /// </example>
    public InBase64 InBase64() => new(this, new Base64());

    /// <summary>The bytes as hex text, two digits a byte, lower case or upper, lower the simplest.</summary>
    /// <returns>The text.</returns>
    /// <example>
    /// <code>
    /// ForAll(Bytes().InHex()).Check(hex =>
    ///     Assert.Equal(hex, Convert.ToHexString(Convert.FromHexString(hex)), ignoreCase: true));
    /// </code>
    /// </example>
    public InHex InHex() => new(this);

    /// <summary>
    /// In a byte string's span: whether it's an edge, then the edge or each byte in its own span,
    /// from its flag where it has one. An edge says the choices the plain path draws it from, so it
    /// shrinks as the same bytes drawn plainly would.
    /// </summary>
    /// <param name="source">The try's choices.</param>
    /// <returns>The bytes.</returns>
    public override byte[] Draw(Source source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var span = source.Open(Label.Bytes);
        var mark = source.Mark;
        byte[] bytes;
        if (source.Edge(EdgeChance))
        {
            bytes = Edge(source);
            source.Plainly(mark, source.CheckedBy(this, bytes, PlainChoices(bytes), Same.Instance));
        }
        else
        {
            bytes = Plain(source);
        }
        source.Close(span);
        return bytes;
    }

    /// <summary>No edge, then each byte, past the least each after a flag, then the end's flag short of the most; none for a size outside the bounds.</summary>
    internal override IReadOnlyList<ulong>? PlainChoices(byte[] value)
    {
        if (value.Length < Sizing.Least || value.Length > Sizing.Most)
        {
            return null;
        }
        var choices = new List<ulong> { 0 };
        for (var index = 0; index < value.Length; index++)
        {
            if (index >= Sizing.Least)
            {
                choices.Add(1);
            }
            choices.Add(value[index]);
        }
        if (value.Length < Sizing.Most)
        {
            choices.Add(0);
        }
        return choices;
    }

    /// <summary>The least bytes, then each past it after a flag, ended by a 0 short of the most.</summary>
    private byte[] Plain(Source source)
    {
        var bytes = new List<byte>();
        while (bytes.Count < Sizing.Least)
        {
            bytes.Add(source.Draw(Each, Label.Element));
        }
        while (bytes.Count < Sizing.Most)
        {
            var flag = source.Mark;
            if (!source.Flag(Sizing.More))
            {
                break;
            }
            bytes.Add(source.Draw(Each, Label.Element, flag));
        }
        return [.. bytes];
    }

    /// <summary>The fixed edges the size bounds allow, in order.</summary>
    private List<byte[]> Fixed() => [.. InvalidUtf8.Where(edge => edge.Length >= Sizing.Least && edge.Length <= Sizing.Most)];

    /// <summary>
    /// An edge, by one even choice over those the size allows: the least size's zero bytes; a size
    /// drawn as the plain path draws one, all zero or all 0xFF; or a fixed edge.
    /// </summary>
    private byte[] Edge(Source source)
    {
        var fixedEdges = Fixed();
        var kind = (int)source.Even((ulong)(Sized - 1 + fixedEdges.Count));
        if (kind >= Sized)
        {
            return [.. fixedEdges[kind - Sized]];
        }
        if (kind == 0)
        {
            return new byte[Sizing.Least];
        }
        var size = Sizing.Least;
        while (size < Sizing.Most && source.Flag(Sizing.More))
        {
            size++;
        }
        return Enumerable.Repeat(kind == 1 ? (byte)0 : byte.MaxValue, size).ToArray();
    }

    /// <summary>Two byte strings are the same when their bytes are.</summary>
    private sealed class Same : IEqualityComparer<byte[]>
    {
        internal static readonly Same Instance = new();

        public bool Equals(byte[]? first, byte[]? second) =>
            first is null || second is null ? first == second : first.AsSpan().SequenceEqual(second);

        public int GetHashCode(byte[] obj) => obj.Length;
    }
}
