using System;
using System.Collections.Generic;
using System.Globalization;
using Proptastic.Choices;
using Proptastic.Report;

namespace Proptastic.Running;

/// <summary>
/// Every value a small domain draws, for <c>.Exhaustively()</c> (decision 47): each runs once, in
/// place of random tries. The values are found by counting through the choices that draw them,
/// each choice's bound found as it's drawn: all 0 first, the simplest, then the last choice below
/// its bound raised by 1 and those after it dropped, as an odometer turns. A draw a filter rejects
/// is still a sequence, so a domain that filters most of what it draws isn't small.
/// </summary>
internal static class Exhaustive
{
    /// <summary>The most values <c>.Exhaustively()</c> runs.</summary>
    internal const int Most = 100_000;

    /// <summary>The most choices one of a small domain's draws takes: past it, a domain that goes on growing isn't small, whatever its count.</summary>
    internal const int Longest = 1_000;

    /// <summary>Each choice sequence <paramref name="draw"/> reads, simplest first, if there are at most <paramref name="most"/> and none takes more than <see cref="Longest"/>; else null.</summary>
    internal static List<Choice[]>? Every(Func<Source, object?[]> draw, int most)
    {
        var found = new List<Choice[]>();
        Choice[] prefix = [];
        while (found.Count < most)
        {
            var source = Source.Replay(prefix);
            draw(source);
            var drawn = source.Typed.Choices;
            found.Add(drawn);
            if (drawn.Length > Longest || AtLeast(found.Count, drawn, most) > (ulong)most)
            {
                return null;
            }
            if (Next(drawn) is not { } next)
            {
                return found;
            }
            prefix = next;
        }
        return null;
    }

    /// <summary>
    /// The fewest sequences there can be, <paramref name="found"/> of them so far and
    /// <paramref name="drawn"/> the last, or some number past <paramref name="most"/>: each choice
    /// still takes the values up to its bound in turn, each at least one sequence of its own, so a
    /// domain with too many is told by its first few draws, not after counting.
    /// </summary>
    private static ulong AtLeast(int found, Choice[] drawn, int most)
    {
        var least = (ulong)found;
        for (var at = 0; at < drawn.Length && least <= (ulong)most; at++)
        {
            least += Math.Min(drawn[at].Bound - drawn[at].Value, (ulong)most);
        }
        return least;
    }

    /// <summary>The sequence after <paramref name="drawn"/>: its last choice below its bound raised by 1, those after it dropped.</summary>
    internal static Choice[]? Next(Choice[] drawn)
    {
        for (var at = drawn.Length - 1; at >= 0; at--)
        {
            if (drawn[at].Value < drawn[at].Bound)
            {
                var next = drawn[..(at + 1)];
                next[at] = new Choice(drawn[at].Value + 1, ulong.MaxValue);
                return next;
            }
        }
        return null;
    }

    /// <summary><c>Side_and_size_agree passed all 24 ways it draws · 2 discarded</c>: what a pass of every value checked (decision 198).</summary>
    internal static string Passed(string test, int ran, int discarded) =>
        $"{test} passed {(ran == 1 ? "the 1 way it draws" : $"all {Grouped(ran)} ways it draws")}"
        + (discarded == 0 ? "" : $" · {Grouped(discarded)} discarded");

    /// <summary><c>Fee passed 100 tries · this draws 40 ways: .Exhaustively() checks them all</c>: the hint a random pass gives when its draws go no more ways than it tried (decision 196).</summary>
    internal static string Hint(string test, int tried, int ways) =>
        $"{test} passed {Run.Counted(tried, "try", "tries")} · this draws {Run.Counted(ways, "way", "ways")}: {Dialect.Hinted(".Exhaustively()")} checks them all";

    /// <summary>The refusal of a property whose draws have more values than <c>.Exhaustively()</c> runs.</summary>
    internal static string TooMany(string test) =>
        $"{test}: {Dialect.Hinted(".Exhaustively()")} runs every value, but its draws have more than {Grouped(Most)}: bound them, or draw them at random";

    private static string Grouped(int count) => count.ToString("N0", CultureInfo.InvariantCulture);
}
