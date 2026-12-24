using System;
using System.Collections.Generic;
using System.Linq;

namespace Proptastic;

/// <summary>
/// The days a date domain draws from, each by its index, earliest first: every day of its range,
/// worked out from its ends, or the days <c>Excluding</c> and <c>On</c> leave, listed once. A draw
/// picks an index, so no day is filtered away and no shrink leaves them.
/// </summary>
internal sealed class AllowedDays
{
    private readonly Day first;
    private readonly Day last;

    private AllowedDays(Day first, Day last, List<Day>? listed)
    {
        this.first = first;
        this.last = last;
        Listed = listed;
    }

    /// <summary>The days a refinement left, in order; null for every day from the first to the last.</summary>
    internal List<Day>? Listed { get; }

    /// <summary>Every day from <paramref name="first"/> to <paramref name="last"/>.</summary>
    internal static AllowedDays Every(Day first, Day last) => new(first, last, null);

    /// <summary>The days from <paramref name="min"/> to <paramref name="max"/> that <paramref name="allowed"/> keeps.</summary>
    internal static AllowedDays Of(Day min, Day max, Func<Day, bool> allowed)
    {
        var days = new List<Day>();
        for (var number = min.Number; number <= max.Number; number++)
        {
            if (allowed(new Day(number)))
            {
                days.Add(new Day(number));
            }
        }
        return new(min, max, days);
    }

    /// <summary>How many days there are.</summary>
    internal ulong Count => Listed is { } days ? (ulong)days.Count : (ulong)(last.Number - first.Number + 1);

    /// <summary>The day at <paramref name="index"/>.</summary>
    internal Day At(ulong index) => Listed is { } days ? days[(int)index] : first.Plus((long)index);

    /// <summary>The index of the day nearest <paramref name="day"/>, the earlier of two as near.</summary>
    internal ulong Nearest(Day day)
    {
        if (Listed is not { } days)
        {
            return (ulong)(Math.Clamp(day.Number, first.Number, last.Number) - first.Number);
        }
        var found = days.BinarySearch(day);
        if (found >= 0)
        {
            return (ulong)found;
        }
        var after = ~found;
        if (after == days.Count)
        {
            return (ulong)days.Count - 1;
        }
        if (after == 0)
        {
            return 0;
        }
        return days[after].Number - day.Number < day.Number - days[after - 1].Number ? (ulong)after : (ulong)after - 1;
    }

    /// <summary>Whether <paramref name="day"/> is one of them.</summary>
    internal bool Has(Day day) => Listed is { } days ? days.BinarySearch(day) >= 0 : day >= first && day <= last;

    /// <summary>The first day.</summary>
    internal Day First => At(0);

    /// <summary>The last day.</summary>
    internal Day Last => At(Count - 1);

    /// <summary>The days <paramref name="each"/> gives that are among these, in order, once each.</summary>
    internal SortedSet<Day> Kept(IEnumerable<Day> each) => [.. each.Where(Has)];
}
