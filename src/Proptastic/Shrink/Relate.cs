using System;
using System.Collections.Generic;
using System.Linq;
using Proptastic.Choices;

namespace Proptastic;

/// <summary>
/// A property's draws brought together once shrinking is stuck (decision 193): where two of them
/// are drawn alike, as many choices under the same bounds, at the last choice they differ at: the
/// higher of the two made equal to the lower, or one or two choices above it there; then both
/// lowered by the same amount there, by twos first, as a whole number's choices step between its
/// signs, then by ones; then either set to its simplest there and the other equal to it, or one or
/// two above. So a list's element is brought together with another's, not the flag that ends the
/// list. A failure that needs <c>b == a + 1</c> stops, lowering one at a time, wherever the search
/// found it; brought together it goes on to <c>a = 0, b = 1</c>. A candidate is kept only where it
/// fails and is simpler than the best so far, as every kept candidate is, so it never keeps a
/// larger input to make a relation.
/// </summary>
internal sealed partial class Shrinker
{
    /// <summary>How far above the lower of two draws the higher is set: equal, then one or two choices up.</summary>
    private static readonly ulong[] Above = [0, 1, 2];

    /// <summary>
    /// How many runs go by between rounds of passes before the property's draws are brought
    /// together, and an amount moved from a number to the next, though the passes aren't stuck:
    /// two draws that must stay one apart, or whose sum must stay above some limit, go down a
    /// little each round, and spend the whole budget on the way, where these take some 20 runs,
    /// or 100.
    /// </summary>
    internal const int RelatedEvery = 500;

    /// <summary>
    /// The best from <paramref name="start"/>, which fails, its draws brought together while that
    /// makes it simpler, within <paramref name="budget"/> runs of <paramref name="test"/>.
    /// </summary>
    internal static Shrunk Related(Typed start, Func<Choice[], Ran> test, int budget)
    {
        var relate = new Shrinker(start, budget, test, nested: true);
        while (relate.RelateDraws())
        {
        }
        return new Shrunk(relate.Current, relate.Steps, relate.Runs);
    }

    /// <summary>What <paramref name="stage"/> found from the best, made the best, and what it cost counted.</summary>
    private void Absorb(Shrunk stage)
    {
        Runs += stage.Runs;
        Steps += stage.Steps;
        Current = stage.Choices;
    }

    /// <summary>Brings each two draws together, the earlier with each later one: whether any was kept.</summary>
    private bool RelateDraws()
    {
        var progress = false;
        var count = Draws(Current.Spans).Count;
        for (var later = 1; later < count; later++)
        {
            for (var earlier = 0; earlier < later; earlier++)
            {
                progress = Relate(earlier, later) || progress;
            }
        }
        return progress;
    }

    /// <summary>Where a draw's choices are, from its first to the place past its last.</summary>
    internal readonly record struct Drawn(int From, int To);

    /// <summary>
    /// The draws in <paramref name="spans"/>: the property's own, at the top, when it has several;
    /// else the fields of the record its one draw is, if it is one.
    /// </summary>
    internal static List<Drawn> Draws(Spans spans)
    {
        var top = spans.Inside(null, Label.Draw);
        if (top.Count == 1)
        {
            var records = spans.Inside(top[0], Label.Record);
            top = records.Count == 0 ? [] : spans.Inside(records[0], Label.Field);
        }
        return [.. top.Select(span => new Drawn(spans.From(span), spans.To(span)))];
    }

    /// <summary>
    /// The draws at <paramref name="earlier"/> and <paramref name="later"/>, if they're drawn alike
    /// but not the same, by the last choice they differ at: the higher made equal to the lower
    /// there, then one or two above it, else both lowered together there, else the lower at its
    /// simplest there and the higher at it or just above.
    /// </summary>
    private bool Relate(int earlier, int later)
    {
        var draws = Draws(Current.Spans);
        var (one, two) = (draws[earlier], draws[later]);
        var place = Differs(Segment(one), Segment(two));
        if (place < 0)
        {
            return false;
        }
        var oneFirst = Simplicity.Shortlex(Segment(one), Segment(two)) != Order.After;
        var (low, high) = oneFirst ? (one, two) : (two, one);
        return Raise(low, high, place)
            || LowerBoth(one.From + place, two.From + place)
            || FromZero(low, high, place);
    }

    /// <summary>
    /// The last place two draws' choices differ at, where they're as many, each under the same
    /// bound; -1 where they aren't, or are the same.
    /// </summary>
    internal static int Differs(IReadOnlyList<Choice> one, IReadOnlyList<Choice> two)
    {
        if (!one.Select(choice => choice.Bound).SequenceEqual(two.Select(choice => choice.Bound)))
        {
            return -1;
        }
        var place = one.Count - 1;
        while (place >= 0 && one[place].Value == two[place].Value)
        {
            place--;
        }
        return place;
    }

    /// <summary>The higher draw, <paramref name="high"/>, made the lower's choices, its choice at <paramref name="place"/> the lower's, then one or two above.</summary>
    private bool Raise(Drawn low, Drawn high, int place)
    {
        foreach (var above in Above)
        {
            if (Raised(Segment(low), place, above) is { } raised
                && Simplicity.Shortlex(raised, Segment(high)) == Order.Before
                && Attempt(Spliced(Current.Choices, high, raised)))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>The best's choices from the draw's first to past its last.</summary>
    private Choice[] Segment(Drawn draw) => Current.Choices[draw.From..draw.To];

    /// <summary><paramref name="low"/> with its choice at <paramref name="place"/> <paramref name="above"/> higher; null past its bound.</summary>
    internal static Choice[]? Raised(IReadOnlyList<Choice> low, int place, ulong above)
    {
        var choice = low[place];
        var value = choice.Value + above;
        return value >= choice.Value && value <= choice.Bound ? ChoiceLists.With(low, place, value) : null;
    }

    /// <summary>
    /// The lower of two draws, <paramref name="low"/>, its choices all 0, else its one at
    /// <paramref name="place"/>, as a list all 0 is empty; and the higher, <paramref name="high"/>,
    /// made it, then one or two above it there: where lowering both together can't reach the least
    /// pair, as a number's choices step between its signs.
    /// </summary>
    private bool FromZero(Drawn low, Drawn high, int place)
    {
        var lower = Segment(low);
        Choice[] simplest = [.. lower.Select(choice => choice with { Value = 0 })];
        return FromZero(low, simplest, high, place) || FromZero(low, ChoiceLists.With(lower, place, 0), high, place);
    }

    private bool FromZero(Drawn low, Choice[] zeroed, Drawn high, int place)
    {
        foreach (var above in Above)
        {
            if (Raised(zeroed, place, above) is { } raised
                && Attempt(Spliced(Spliced(Current.Choices, low, zeroed), high, raised)))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// The choices at <paramref name="first"/> and <paramref name="second"/> lowered by the same
    /// amount, as far as still fails: by twos first, which keep a number's sign where its choices
    /// step between signs, then by ones.
    /// </summary>
    private bool LowerBoth(int first, int second)
    {
        var (one, two) = (Value(first), Value(second));
        foreach (var step in (ulong[])[2, 1])
        {
            var most = Math.Min(one, two) / step;
            // Kept of the most steps kept back: 0 lowers both by every step, most by none.
            bool Lowered(ulong kept)
            {
                var by = (most - kept) * step;
                return AttemptValues((first, one - by), (second, two - by));
            }
            if (most != 0 && (Lowered(0) || Halve(most, Lowered)))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary><paramref name="into"/> with the draw <paramref name="at"/>'s choices replaced by <paramref name="by"/>, as many.</summary>
    private static Choice[] Spliced(Choice[] into, Drawn at, Choice[] by) => [.. into[..at.From], .. by, .. into[at.To..]];
}
