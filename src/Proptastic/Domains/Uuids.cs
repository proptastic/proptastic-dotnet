using System;
using System.Buffers.Binary;

namespace Proptastic;

/// <summary>
/// UUIDs of version 4 and 7, version 4 first, as <c>Guid</c>s: made by <c>Uuids()</c>. Their
/// version and variant are set by construction, so no draw is invalid; about one try in five is
/// the nil UUID or the max. A counterexample shrinks toward the UUID whose drawn bits are all zero,
/// <c>00000000-0000-4000-8000-000000000000</c>, still a version 4. Version 7's first 48 bits are a
/// time in milliseconds; both versions draw them as bits.
/// </summary>
internal sealed class Uuids : Domain<Guid>
{
    /// <summary>How often a draw is an edge, the nil UUID or the max: the contract's <c>calendar.edgeShare</c>.</summary>
    private const double EdgeShare = 0.2;

    /// <summary>The drawn bits of the high half: all but the version's 4.</summary>
    private const ulong HighBits = (1UL << 60) - 1;

    /// <summary>The drawn bits of the low half: all but the variant's 2.</summary>
    private const ulong LowBits = (1UL << 62) - 1;

    /// <summary>The variant's bits, <c>10</c>, at the top of the low half: RFC 9562's.</summary>
    private const ulong Variant = 1UL << 63;

    internal override string Shape => "Uuids()";

    /// <summary>
    /// The version, then the bits, then whether an edge takes their place: so the nil UUID's
    /// choices are the anchor's and more, and a counterexample shrinks to the anchor, not to it.
    /// </summary>
    public override Guid Draw(Source source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var version = source.Even(1) == 0 ? 4UL : 7UL;
        var high = source.Even(HighBits);
        var low = source.Even(LowBits);
        if (source.Edge(EdgeShare))
        {
            return source.Even(1) == 0 ? Guid.Empty : Guid.AllBitsSet;
        }
        var most = ((high >> 12) << 16) | (version << 12) | (high & 0xFFF);
        return FromHalves(most, Variant | low);
    }

    /// <summary>The UUID whose 128 bits are <paramref name="most"/> then <paramref name="least"/>, in RFC 9562's order.</summary>
    internal static Guid FromHalves(ulong most, ulong least)
    {
        Span<byte> low = stackalloc byte[8];
        BinaryPrimitives.WriteUInt64BigEndian(low, least);
        return new Guid((int)(most >> 32), (short)(most >> 16), (short)most, low[0], low[1], low[2], low[3], low[4], low[5], low[6], low[7]);
    }
}
