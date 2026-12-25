using System;
using System.Collections.Generic;
using System.Linq;

namespace Proptastic;

/// <summary>The days a date domain draws from, and how: made once, when the domain is.</summary>
internal sealed class Days : Domain<Day>
{
    /// <summary>The most days a refined domain's range spans: as many as exhaustively runs at most.</summary>
    private const long MostDays = 100_000;

    private readonly AllowedDays days;

    /// <summary>Each edge class's members, nearest the anchor first.</summary>
    private readonly List<List<Day>> edges;

    /// <summary>Each day that's an edge, with its choices as one: its class's, then its own, the first class it's in.</summary>
    private readonly Dictionary<Day, ulong[]> asEdges = [];

    /// <summary>Each draw's offset from the anchor's index, from 0 outwards.</summary>
    private readonly Whole offsets;

    /// <summary>The index of the allowed day nearest the anchor.</summary>
    private readonly ulong anchor;

    private Days(AllowedDays days, (Day Min, Day Max) bounds)
    {
        this.days = days;
        Bounds = bounds;
        anchor = days.Nearest(Calendar.Anchor);
        offsets = new Whole(Key(-(long)anchor), Key((long)(days.Count - 1 - anchor)), Whole.SignBit);
        edges = CalendarEdges.Of(days, Calendar.Anchor);
        for (var kind = 0; kind < edges.Count; kind++)
        {
            for (var member = 0; member < edges[kind].Count; member++)
            {
                asEdges.TryAdd(edges[kind][member], [1, (ulong)kind, (ulong)member]);
            }
        }
    }

    /// <summary>The first and last days of its range, allowed or not.</summary>
    internal (Day Min, Day Max) Bounds { get; }

    /// <summary>
    /// The days between <paramref name="bounds"/> that none of
    /// <paramref name="leaving"/> leaves out, a domain written as <paramref name="said"/>. A bound
    /// not said is the window's end, or a window's length past the other bound where it has left
    /// the window, within <paramref name="limits"/>, the days the type holds. Refused with no day,
    /// or listing more than 100,000.
    /// </summary>
    internal static Days Of(string said, (Day? Low, Day? High) bounds, IReadOnlyList<Func<Day, bool>> leaving, (Day First, Day Last) limits)
    {
        var window = Calendar.Latest.Number - Calendar.Earliest.Number;
        Day Past(Day bound, long direction) => new(Math.Clamp(bound.Number + direction * window, limits.First.Number, limits.Last.Number));
        var min = bounds.Low ?? (bounds.High is { } high && high < Calendar.Earliest ? Past(high, -1) : Calendar.Earliest);
        var max = bounds.High ?? (bounds.Low is { } low && low > Calendar.Latest ? Past(low, 1) : Calendar.Latest);
        return new Days(Allowed(said, min, max, leaving), (min, max));
    }

    private static AllowedDays Allowed(string said, Day min, Day max, IReadOnlyList<Func<Day, bool>> leaving)
    {
        if (min > max)
        {
            throw new ArgumentException($"proptastic: {said} has no values, because {min} is after {max}.\nSwap the bounds, or drop one.");
        }
        if (leaving.Count == 0)
        {
            return AllowedDays.Every(min, max);
        }
        if (max.Number - min.Number + 1 > MostDays)
        {
            throw new ArgumentException(
                $"proptastic: {said} lists the days it draws from, but its range has more than 100,000: bound it within 100,000 days");
        }
        var days = AllowedDays.Of(min, max, day => !leaving.Any(leave => leave(day)));
        return days.Count > 0 ? days : throw new ArgumentException($"proptastic: {said} leaves no day to draw between {min} and {max}");
    }

    /// <summary>A signed offset's key.</summary>
    private static UInt128 Key(long offset) => (UInt128)(Int128)offset ^ Whole.SignBit;

    internal override string Shape => "Days";

    /// <summary>
    /// Whether it's an edge; an edge's class and its member; else its offset from the anchor, each
    /// as likely as another, as the calendar's edges are its own.
    /// </summary>
    public override Day Draw(Source source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var mark = source.Mark;
        if (source.Edge(Calendar.EdgeShare))
        {
            var members = edges[(int)source.Even((ulong)edges.Count - 1)];
            var edge = members[(int)source.Even((ulong)members.Count - 1)];
            source.Plainly(mark, source.Checked(this, edge, PlainChoices(edge)));
            return edge;
        }
        var offset = (long)(Int128)(offsets.Evenly(source) ^ Whole.SignBit);
        var day = days.At((ulong)((long)anchor + offset));
        if (asEdges.TryGetValue(day, out var asEdge))
        {
            source.AsEdge(mark, source.Checked(this, day, asEdge));
        }
        return day;
    }

    /// <summary>No edge, then the day's offset from the anchor among the allowed days.</summary>
    internal override IReadOnlyList<ulong>? PlainChoices(Day value)
    {
        var index = days.Nearest(value);
        if (days.At(index) != value)
        {
            return null;
        }
        return offsets.ChoicesOf(Key((long)index - (long)anchor)) is { } offset ? [0, .. offset] : null;
    }
}
