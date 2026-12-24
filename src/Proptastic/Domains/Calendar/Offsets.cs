using System;
using System.Collections.Generic;
using System.Linq;

namespace Proptastic;

/// <summary>
/// Fixed offsets from UTC, as <see cref="TimeSpan"/>: made by <c>Offsets()</c>. Whole minutes from
/// -14:00 to +14:00, the ones a <see cref="DateTimeOffset"/> takes, where the other editions reach
/// 18 hours (N2); about one try in five an edge, UTC, -03:30, +05:30, +05:45, -09:30, -12:00,
/// +12:45 or +14:00, nearest UTC first. A counterexample shrinks toward UTC.
/// </summary>
internal sealed class Offsets : Domain<TimeSpan>
{
    /// <summary>How often an offset is an edge: the contract's <c>calendar.edgeShare</c>.</summary>
    private const double EdgeShare = 0.2;

    /// <summary>The most minutes from UTC an offset is, either way: as far as a <see cref="DateTimeOffset"/> takes.</summary>
    private const long MostMinutes = 14 * 60;

    /// <summary>
    /// The edges, in minutes east of UTC, nearest UTC first, east before west where as near: the
    /// contract's but its ±18:00, which no <see cref="DateTimeOffset"/> takes (N2).
    /// </summary>
    private static readonly long[] EdgeMinutes = [0, -(3 * 60 + 30), 5 * 60 + 30, 5 * 60 + 45, -(9 * 60 + 30), -12 * 60, 12 * 60 + 45, 14 * 60];

    private static readonly Whole Minutes = new(Key(-MostMinutes), Key(MostMinutes), Whole.SignBit);

    internal override string Shape => "Offsets()";

    /// <summary>Whether it's an edge, and which; else its minutes, each as likely as another.</summary>
    public override TimeSpan Draw(Source source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var mark = source.Mark;
        if (source.Edge(EdgeShare))
        {
            var edge = TimeSpan.FromMinutes(EdgeMinutes[source.Even((ulong)EdgeMinutes.Length - 1)]);
            source.Plainly(mark, source.Checked(this, edge, PlainChoices(edge)));
            return edge;
        }
        return TimeSpan.FromMinutes((long)(Int128)(Minutes.Evenly(source) ^ Whole.SignBit));
    }

    /// <summary>No edge, then the offset's whole minutes.</summary>
    internal override IReadOnlyList<ulong>? PlainChoices(TimeSpan value) =>
        value.Ticks % TimeSpan.TicksPerMinute == 0 && Minutes.ChoicesOf(Key(value.Ticks / TimeSpan.TicksPerMinute)) is { } index ? [0, .. index] : null;

    /// <summary>The edges, as offsets.</summary>
    internal static IEnumerable<TimeSpan> EdgeOffsets => EdgeMinutes.Select(minutes => TimeSpan.FromMinutes(minutes));

    private static UInt128 Key(long minutes) => (UInt128)(Int128)minutes ^ Whole.SignBit;
}
