using System;
using System.Collections.Generic;
using System.Linq;
using Proptastic.Choices;
using Proptastic.Random;

namespace Proptastic.Running;

/// <summary>
/// The climb toward one label's highest score (decision 177), a port of Java's, draw for draw.
/// Each try starts from the best so far: joined to another good one, the best up to a point and
/// the other from any point; or with a few choices changed. The way that has been paying off is
/// taken more often. A change of one choice that scored higher is made again, twice as far, until
/// it stops helping, then half as far until nothing is left of it.
/// </summary>
internal sealed class Climb
{
    /// <summary>How many of the best tries are kept to join to: few, so each is worth joining.</summary>
    private const int Good = 8;

    private readonly List<(double Score, Choice[] Drawn)> good = [];
    private readonly Way join = new();
    private readonly Way change = new();

    /// <summary>A change that helped, made again: taken whenever there is one, so its odds say nothing.</summary>
    private readonly Way again = new();

    /// <summary>How the running try was made; null once its score is known.</summary>
    private Way? running;

    /// <summary>The choice the last change that helped was to, and how far it moved; -1 for none.</summary>
    private int at = -1;

    private long moved;

    /// <summary>The highest score so far.</summary>
    internal double Best => good[0].Score;

    /// <summary>Keeps a try's score, and learns from it if it's the one this climb made.</summary>
    internal void Scored(double score, Choice[] drawn)
    {
        Settle(good.Count > 0 && score > Best);
        var place = 0;
        while (place < good.Count && good[place].Score >= score)
        {
            place++;
        }
        good.Insert(place, (score, drawn));
        if (good.Count > Good)
        {
            good.RemoveAt(Good);
        }
    }

    /// <summary>The next try's choices, once a try has scored.</summary>
    internal Choice[] Next(Splittable random)
    {
        Settle(false); // one that said no score, such as a discarded one, didn't help
        var from = good[0].Drawn;
        if (from.Length == 0)
        {
            return from;
        }
        if (Further(from) is { } further)
        {
            running = again;
            return further;
        }
        if (random.NextDouble() * (join.Odds + change.Odds) < join.Odds)
        {
            running = join;
            return Joined(random, from, good[random.Below(good.Count)].Drawn);
        }
        running = change;
        return random.NextBoolean() ? ChangedOne(random, from) : ChangedFew(random, from);
    }

    /// <summary>Learns whether the running try scored higher than any before it.</summary>
    private void Settle(bool higher)
    {
        if (running is null)
        {
            return;
        }
        running.Made(higher);
        if (higher)
        {
            moved = running == again && (moved == long.MinValue || Math.Abs(moved) < long.MaxValue / 2) ? unchecked(moved * 2) : moved;
        }
        else
        {
            moved = running == again ? moved / 2 : 0;
        }
        at = moved == 0 ? -1 : at;
        running = null;
    }

    /// <summary>The last change that helped, made again; null if none did or it's at the choice's end.</summary>
    private Choice[]? Further(Choice[] from)
    {
        if (at < 0 || at >= from.Length)
        {
            return null;
        }
        var value = from[at].Value;
        var to = unchecked(value + (ulong)moved);
        // Choices are unsigned: one that wrapped round moved the other way.
        var onward = to > value == moved > 0;
        if (onward && to <= from[at].Bound)
        {
            return With(from, at, to);
        }
        at = -1;
        return null;
    }

    private static Choice[] Joined(Splittable random, Choice[] from, Choice[] other)
    {
        var cut = random.Below(from.Length + 1);
        var theirs = random.Below(other.Length + 1);
        return [.. from[..cut], .. other[theirs..]];
    }

    private Choice[] ChangedOne(Splittable random, Choice[] from)
    {
        at = random.Below(from.Length);
        var to = Mutations.Changed(random, from[at].Value, from[at].Bound);
        moved = unchecked((long)(to - from[at].Value));
        return With(from, at, to);
    }

    /// <summary>One to three choices changed, as a score may need two to move at once.</summary>
    private Choice[] ChangedFew(Splittable random, Choice[] from)
    {
        at = -1;
        moved = 0;
        var next = from;
        for (var changes = random.Below(3); changes >= 0; changes--)
        {
            var place = random.Below(next.Length);
            next = With(next, place, Mutations.Changed(random, next[place].Value, next[place].Bound));
        }
        return next;
    }

    private static Choice[] With(Choice[] choices, int place, ulong value)
    {
        var copy = choices.ToArray();
        copy[place] = copy[place] with { Value = value };
        return copy;
    }

    /// <summary>A way to make a try: how many it made, and how many scored higher than any before.</summary>
    private sealed class Way
    {
        private int made;
        private int paid;

        /// <summary>How often it pays, as if it had once in two tries before any.</summary>
        internal double Odds => (paid + 1.0) / (made + 2.0);

        internal void Made(bool higher)
        {
            made++;
            paid += higher ? 1 : 0;
        }
    }
}

/// <summary>Changes to a choice, for <c>Target</c>'s climb: each leaves a choice any domain can replay, within its bound.</summary>
internal static class Mutations
{
    /// <summary>The longest span a search deletes, duplicates or copies.</summary>
    private const int Span = 8;

    /// <summary>
    /// <paramref name="from"/> changed one to four times, each a choice changed as
    /// <see cref="Changed"/> changes one, a span deleted or duplicated, spliced with one of
    /// <paramref name="others"/>, or a span of one copied over, as Java's <c>Mutations.mutated</c>
    /// does, for a search (decision 69).
    /// </summary>
    internal static Choice[] Mutated(Splittable random, Choice[] from, IReadOnlyList<Choice[]> others)
    {
        var next = from;
        for (var change = random.Below(4); change >= 0; change--)
        {
            var other = others.Count == 0 ? from : others[random.Below(others.Count)];
            next = Once(random, next, other);
        }
        return next;
    }

    private static Choice[] Once(Splittable random, Choice[] from, Choice[] other)
    {
        if (from.Length == 0)
        {
            return other;
        }
        return random.Below(5) switch
        {
            0 => Deleted(random, from),
            1 => Duplicated(random, from),
            2 => Spliced(random, from, other),
            3 => Copied(random, from, other),
            _ => ChangedOne(random, from),
        };
    }

    private static Choice[] ChangedOne(Splittable random, Choice[] from)
    {
        var at = random.Below(from.Length);
        var copy = from.ToArray();
        copy[at] = copy[at] with { Value = Changed(random, from[at].Value, from[at].Bound) };
        return copy;
    }

    private static Choice[] Deleted(Splittable random, Choice[] from)
    {
        var span = Math.Min(from.Length, random.Below(Span) + 1);
        var at = random.Below(from.Length - span + 1);
        return [.. from[..at], .. from[(at + span)..]];
    }

    private static Choice[] Duplicated(Splittable random, Choice[] from)
    {
        var span = Math.Min(from.Length, random.Below(Span) + 1);
        var at = random.Below(from.Length - span + 1);
        return [.. from[..(at + span)], .. from[at..(at + span)], .. from[(at + span)..]];
    }

    /// <summary><paramref name="from"/> up to a point, then <paramref name="other"/>'s from there.</summary>
    private static Choice[] Spliced(Splittable random, Choice[] from, Choice[] other)
    {
        var cut = random.Below(from.Length + 1);
        var theirs = Math.Min(cut, other.Length);
        return [.. from[..cut], .. other[theirs..]];
    }

    /// <summary>A span of <paramref name="other"/>'s written over <paramref name="from"/>'s at the same place.</summary>
    private static Choice[] Copied(Splittable random, Choice[] from, Choice[] other)
    {
        if (other.Length == 0)
        {
            return from;
        }
        var at = random.Below(other.Length);
        var span = Math.Min(other.Length - at, random.Below(Span) + 1);
        if (at >= from.Length)
        {
            return from;
        }
        var end = Math.Min(at + span, from.Length);
        return [.. from[..at], .. other[at..end], .. from[end..]];
    }

    /// <summary>
    /// <paramref name="value"/> changed within <c>[0, bound]</c>, unsigned: one up or down, a step of
    /// up to 16 either way, doubled, halved, to its bound or to 0, or anywhere, as Java's
    /// <c>Mutations.changed</c> does, with its signed arithmetic.
    /// </summary>
    internal static ulong Changed(Splittable random, ulong value, ulong bound)
    {
        var signed = unchecked((long)value);
        var moved = Moved(random, signed, bound);
        var anywhere = random.Below(8) == 0;
        if (bound == 0)
        {
            return 0;
        }
        if (anywhere)
        {
            return Anywhere(random, bound);
        }
        if (moved < 0 && signed >= 0 && moved < signed)
        {
            return 0;
        }
        return unchecked((ulong)moved) > bound ? bound : unchecked((ulong)moved);
    }

    /// <summary><paramref name="signed"/> moved one of eight ways, drawn: one up or down, a step of up to 16 either way, doubled, halved, to <paramref name="bound"/>, or to 0.</summary>
    private static long Moved(Splittable random, long signed, ulong bound) => random.Below(8) switch
    {
        0 => unchecked(signed + 1),
        1 => unchecked(signed - 1),
        2 => unchecked(signed + random.OneToSixteen()),
        3 => unchecked(signed - random.OneToSixteen()),
        4 => unchecked(signed * 2),
        5 => signed / 2,
        6 => unchecked((long)bound),
        _ => 0,
    };

    /// <summary>A value drawn evenly from <c>[0, bound]</c>, unsigned, up to a long's every value.</summary>
    internal static ulong Anywhere(Splittable random, ulong bound)
    {
        if (bound < long.MaxValue)
        {
            return (ulong)random.LongBelow((long)bound + 1);
        }
        // A bound of 2^63 - 1 or more: a draw past it is drawn again, at most one in two.
        var drawn = random.NextLong();
        while (drawn > bound)
        {
            drawn = random.NextLong();
        }
        return drawn;
    }
}

/// <summary>
/// Targeted tries, for <c>Target</c> (decision 62): the first quarter of a run's tries are drawn
/// at random and the best kept with their choices; every try after that takes the next step of a
/// label's <see cref="Climb"/>, the labels in turn, from a stream of its own, keyed on the run's
/// seed, so the random tries draw what they would without a target.
/// </summary>
internal sealed class Targeting(ulong seed)
{
    /// <summary>Mixed into the run's seed for the targeted tries' own stream, as Java's is.</summary>
    internal const ulong Mixed = 0x7A26E7ED5EED;

    private readonly OrderedDictionary<string, Climb> climbs = new();
    private readonly Splittable random = new(seed ^ Mixed);
    private int turn;

    /// <summary>Whether any try has scored, so there's something to climb from.</summary>
    internal bool Started => climbs.Count > 0;

    /// <summary>Keeps each label's score of a try, if it's among that label's best so far.</summary>
    internal void Scored(IReadOnlyDictionary<string, double> scores, Choice[] drawn)
    {
        foreach (var (label, score) in scores)
        {
            if (!climbs.TryGetValue(label, out var climb))
            {
                climb = new Climb();
                climbs.Add(label, climb);
            }
            climb.Scored(score, drawn);
        }
    }

    /// <summary>The best score so far, by label, for the run's event.</summary>
    internal IEnumerable<KeyValuePair<string, double>> Scores() => climbs.Select(climb => KeyValuePair.Create(climb.Key, climb.Value.Best));

    /// <summary>The next try's choices: a step of a label's climb, the labels in turn.</summary>
    internal Choice[] Next() => climbs.GetAt(turn++ % climbs.Count).Value.Next(random);
}
