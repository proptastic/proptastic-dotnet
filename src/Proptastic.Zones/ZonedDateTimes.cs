using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using NodaTime;
using NodaTime.TimeZones;

namespace Proptastic;

/// <summary>
/// Date-times placed in zones (decisions 81 and 91): made by <c>DateTimes().InZones(…)</c>. A
/// date-time, then a zone, as a NodaTime <see cref="ZonedDateTime"/>. In a region zone, about one
/// try in five is an edge instead: one of the zone's transitions whose every edge falls in the
/// range, found from the zone's rules as the run draws it, never from a list, nearest the anchor
/// first, then a second, an hour or a day before or after it. A wall time the zone skips moves
/// later by the gap; one it repeats takes the earlier offset, or, as a choice drawn at random, the
/// later.
/// </summary>
public sealed class ZonedDateTimes : Domain<ZonedDateTime>
{
    /// <summary>
    /// How far from a transition an edge is, in seconds, the nearest first: a second, an hour and a
    /// day, each before and after it (the contract's <c>calendar.zoneEdgeSeconds</c>).
    /// </summary>
    internal static readonly IReadOnlyList<long> Widths = [-1, 1, -3_600, 3_600, -86_400, 86_400];

    /// <summary>
    /// The last day a zoned date-time is drawn on: NodaTime's instants end with 9999, so this leaves
    /// room for a zone's offset, a transition's search two days around the range, and a day's edge.
    /// </summary>
    private static readonly Day LastDay = Day.Of(9_999, 12, 25);

    private readonly Stamps stamps;
    private readonly Domain<DateTimeZone> zones;

    /// <summary>The first wall time drawn and the last, which every edge falls within.</summary>
    private readonly (Stamp First, Stamp Last) walls;

    /// <summary>Each region zone's transitions whose every edge falls in the range, nearest the anchor first, found the first time the zone is drawn.</summary>
    private readonly ConcurrentDictionary<DateTimeZone, Instant[]> transitions = new(ReferenceEqualityComparer.Instance);

    internal ZonedDateTimes(Stamps stamps, Domain<DateTimeZone> zones)
    {
        this.stamps = stamps;
        this.zones = zones;
        var (first, last) = stamps.Drawn.Bounds;
        walls = (stamps.Low ?? new Stamp(first, new Time(0)), stamps.High ?? new Stamp(last, new Time(Time.Day - 1)));
        if (walls.Last.Day > LastDay)
        {
            throw new ArgumentException(
                $"proptastic: {stamps.Said}.InZones(…) reaches days a zoned date-time can't hold with its zone's offset: it draws from {walls.First} to {walls.Last}.\n"
                + $"Bound it by {LastDay}, as in .AtMost(new DateTime(9999, 12, 25, 0, 0, 0)).");
        }
    }

    internal override string? Refusal => zones.Refusal;

    internal override string Shape => $"{stamps.Said}.InZones({zones.Shape})";

    /// <summary>Whether <paramref name="zone"/>'s offset can change: a region zone's, not UTC's or a fixed offset's.</summary>
    internal static bool IsRegion(DateTimeZone zone) => zone.MinOffset != zone.MaxOffset;

    /// <summary>
    /// A date-time, then a zone; in a region zone, about one try in five a transition's edge, else
    /// the date-time placed there, a repeated wall time at its later offset as a choice.
    /// </summary>
    public override ZonedDateTime Draw(Source source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var mark = source.Mark;
        var local = Local(stamps.Drawn.Draw(source));
        var zoneMark = source.Mark;
        var zone = source.Draw(zones);
        if (!IsRegion(zone))
        {
            return local.InZone(zone, Resolvers.LenientResolver);
        }
        source.DrewRegionZone();
        var edges = EdgesOf(zone);
        List<ulong> zoneChoices = [.. source.Since(zoneMark).Select(choice => choice.Value)];
        if (edges.Length > 0 && source.Edge(Calendar.EdgeShare))
        {
            var at = edges[(int)source.Even((ulong)edges.Length - 1)];
            var width = Widths[(int)source.Even((ulong)Widths.Count - 1)];
            var edge = (at + Duration.FromSeconds(width)).InZone(zone);
            source.Plainly(mark, source.Checked(this, edge, PlainChoicesOf(edge, zoneChoices)));
            return edge;
        }
        var placed = zone.MapLocal(local);
        return placed.Count == 2 && source.Flag(0.5) ? placed.Last() : local.InZone(zone, Resolvers.LenientResolver);
    }

    /// <summary>
    /// The choices the plain path draws <paramref name="edge"/> from: its wall time, the zone as
    /// <paramref name="zoneChoices"/> drew it, no edge, then the later offset where the zone
    /// repeats the wall time.
    /// </summary>
    private List<ulong>? PlainChoicesOf(ZonedDateTime edge, List<ulong> zoneChoices)
    {
        if (stamps.Drawn.PlainChoices(StampOf(edge.LocalDateTime)) is not { } wall)
        {
            return null;
        }
        var earlier = edge.Zone.MapLocal(edge.LocalDateTime).First();
        List<ulong> later = earlier.ToInstant() == edge.ToInstant() ? [] : [1];
        return [.. wall, .. zoneChoices, 0, .. later];
    }

    /// <summary>
    /// <paramref name="zone"/>'s transitions whose every edge falls in the range, nearest the
    /// anchor first: none on a grid, as a second either side of a transition is off it.
    /// </summary>
    private Instant[] EdgesOf(DateTimeZone zone) =>
        stamps.Grid is not null ? [] : transitions.GetOrAdd(zone, Within);

    /// <summary>
    /// <paramref name="zone"/>'s transitions, the instants its offset changes, whose every edge
    /// falls in the range, nearest the anchor first, the earlier of two as near.
    /// </summary>
    private Instant[] Within(DateTimeZone zone)
    {
        // A transition whose edges are all in the range is within a day and an offset, at most 26
        // hours, of it: two days either side finds every one.
        var from = InstantOf(walls.First with { Day = walls.First.Day.Plus(-2) });
        var to = InstantOf(walls.Last with { Day = walls.Last.Day.Plus(2) });
        var anchor = InstantOf(new Stamp(Calendar.Anchor, new Time(0)));
        return [.. Transitions(zone, from, to)
            .Where(at => Widths.All(width => InRange(StampOf(at.Plus(Duration.FromSeconds(width)).InZone(zone).LocalDateTime))))
            .OrderBy(at => Math.Abs(at.ToUnixTimeTicks() - anchor.ToUnixTimeTicks()))
            .ThenBy(at => at)];
    }

    /// <summary>The instants after <paramref name="from"/> and before <paramref name="to"/> where <paramref name="zone"/>'s offset changes: where only its name or summer-time flag changes isn't one.</summary>
    private static IEnumerable<Instant> Transitions(DateTimeZone zone, Instant from, Instant to)
    {
        var before = zone.GetUtcOffset(from);
        foreach (var interval in zone.GetZoneIntervals(from, to))
        {
            if (interval.HasStart && interval.Start > from && interval.WallOffset != before)
            {
                yield return interval.Start;
            }
            before = interval.WallOffset;
        }
    }

    private bool InRange(Stamp wall) => wall >= walls.First && wall <= walls.Last;

    /// <summary>The calendar's date-time as NodaTime's.</summary>
    internal static LocalDateTime Local(Stamp stamp)
    {
        var (year, month, day) = stamp.Day.Civil();
        return new LocalDate((int)year, month, day).At(LocalTime.FromNanosecondsSinceMidnight((long)stamp.Time.Nanos));
    }

    /// <summary>NodaTime's date-time as the calendar's.</summary>
    internal static Stamp StampOf(LocalDateTime local) =>
        new(Day.Of(local.Year, local.Month, local.Day), new Time((ulong)local.NanosecondOfDay));

    /// <summary>The instant <paramref name="stamp"/> is in UTC.</summary>
    private static Instant InstantOf(Stamp stamp) => Local(stamp).InUtc().ToInstant();
}
