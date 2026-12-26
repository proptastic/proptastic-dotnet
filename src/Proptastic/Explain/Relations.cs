using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using Proptastic.Choices;
using Proptastic.Report;

namespace Proptastic.Explain;

/// <summary>How a later draw follows an earlier one (decision 193).</summary>
internal enum Relation
{
    /// <summary><c>b = a</c></summary>
    Same,

    /// <summary><c>b = a + 1</c></summary>
    Next,

    /// <summary><c>b = a - 1</c></summary>
    Previous,

    /// <summary><c>b = -a</c></summary>
    Negated,
}

/// <summary>What the check of relations knows of a failure's draws: each value, its name, and whether it's kept as it is.</summary>
/// <param name="Values">Each draw's value, as the shrunk input draws it.</param>
/// <param name="Names">Each draw's name, null for one with none.</param>
/// <param name="Kept">Whether each draw is said as it is: one that didn't matter, or whose parts are left out.</param>
internal sealed record Related(IReadOnlyList<object?> Values, IReadOnlyList<string?> Names, IReadOnlyList<bool> Kept);

/// <summary>
/// How a shrunk counterexample's draws relate (decision 193): a later draw of the same type as an
/// earlier one, equal to it, one more, one less or its negation, said by it on the counterexample
/// line, <c>a = 0, b = a + 1</c>, where the failure holds whatever the earlier draw is so long as
/// the later one follows it. The earlier draw is tried at its simplest value, then drawn afresh
/// <c>PROPTASTIC_REDRAWS</c> times, the later one made to follow it and the rest held as shrinking
/// left them; the relation is said when every counted try fails the same way, and at least half
/// are counted.
/// </summary>
internal static class Relations
{
    /// <summary>The most relations checked in one failure, so a property of many draws of one type costs at most this many relations' redraws.</summary>
    internal const int Most = 4;

    /// <summary>Mixed into the run's seed for the streams an earlier draw is drawn afresh from: every edition's constant.</summary>
    private const ulong Key = 0x7265_6C61_7465_7300;

    /// <summary>
    /// How far a later draw's last choice is moved from the earlier draw's to make it follow: a
    /// number one more, one less or negated is a choice or a few from it.
    /// </summary>
    private static readonly int[] Nudges = [0, 1, -1, 2, -2, 3, -3, 4, -4];

    /// <summary>
    /// Each draw as the counterexample says it where that isn't its value: with its parts left out,
    /// as <paramref name="explained"/> says, or by an earlier draw it follows; null for the rest.
    /// The draws <paramref name="explained"/> says didn't matter, or have parts left out, are said
    /// as they are.
    /// </summary>
    /// <param name="redrawing">What the explain phase draws afresh from.</param>
    /// <param name="draw">The property's draws from a source, each value in order.</param>
    /// <param name="names">Each draw's name, null for one with none.</param>
    /// <param name="explained">The draws that didn't matter, and each draw with its parts left out.</param>
    internal static IReadOnlyList<Spelled?> General(
        Redrawing redrawing, Func<Source, object?[]> draw, IReadOnlyList<string?> names, (IReadOnlyList<int> Free, IReadOnlyList<Spelled?> Elided) explained)
    {
        var values = draw(Source.Replay(redrawing.Shrunk));
        var elided = explained.Elided;
        bool[] kept = [.. values.Select((_, place) => explained.Free.Contains(place) || elided.ElementAtOrDefault(place) is not null)];
        var said = Said(redrawing, draw, new Related(values, names, kept));
        if (said.All(each => each is null))
        {
            return elided;
        }
        return [.. values.Select((_, place) => said[place] is { } relation ? new Text(relation) : elided.ElementAtOrDefault(place))];
    }

    /// <summary>
    /// Each draw said by an earlier one, where a relation holds, as the counterexample says it,
    /// <c>a + 1</c>; null for the others. Only a draw with a name can be said, and only by one
    /// with a name, of its type; none that is kept as it is.
    /// </summary>
    /// <param name="redrawing">What the explain phase draws afresh from.</param>
    /// <param name="draw">The property's draws from a source, each value in order.</param>
    /// <param name="related">The shrunk input's draws.</param>
    internal static IReadOnlyList<string?> Said(Redrawing redrawing, Func<Source, object?[]> draw, Related related)
    {
        var count = related.Values.Count;
        var said = new string?[count];
        if (redrawing.Redraws == 0)
        {
            return said;
        }
        var checkedSoFar = 0;
        for (var later = 1; later < count; later++)
        {
            (said[later], checkedSoFar) = SaidOf((redrawing, draw), related, later, checkedSoFar);
        }
        return said;
    }

    /// <summary>
    /// The draw at <paramref name="later"/> as the first earlier one it follows says it, checking
    /// relations until <see cref="Most"/> are checked in all; null where none holds. How many
    /// are checked so far, those it checked added.
    /// </summary>
    private static (string? Said, int Checked) SaidOf(
        (Redrawing Redrawing, Func<Source, object?[]> Draw) explain, Related related, int later, int checkedSoFar)
    {
        for (var earlier = 0; earlier < later && checkedSoFar < Most; earlier++)
        {
            if (RelationOf(related, earlier, later) is not { } relation || related.Names[earlier] is not { } name)
            {
                continue;
            }
            checkedSoFar++;
            if (Holds(explain.Redrawing, explain.Draw, new Pair(earlier, later, relation, related.Values.Count)))
            {
                return (Saying(relation, name), checkedSoFar);
            }
        }
        return (null, checkedSoFar);
    }

    /// <summary>A relation to check: the later draw following the earlier one, whose span is drawn afresh, of <c>Count</c> draws.</summary>
    internal sealed record Pair(int Earlier, int Later, Relation Relation, int Count);

    /// <summary>
    /// The relation the draw at <paramref name="later"/> holds to the one at
    /// <paramref name="earlier"/>, if both have names, share a type, and neither is kept as it is.
    /// </summary>
    private static Relation? RelationOf(Related related, int earlier, int later)
    {
        bool Open(int place) => !related.Kept[place] && related.Names[place] is not null;
        var (one, other) = (related.Values[earlier], related.Values[later]);
        if (!Open(earlier) || !Open(later) || one is null || other is null || one.GetType() != other.GetType())
        {
            return null;
        }
        return Between(Shown.Decimal(one), Shown.Decimal(other), IsWhole(one));
    }

    /// <summary>Whether <paramref name="value"/> is a whole number, compared with another as a number.</summary>
    internal static bool IsWhole(object value) =>
        value is sbyte or byte or short or ushort or int or uint or long or ulong or Int128 or UInt128 or BigInteger;

    /// <summary>
    /// The relation the draw written <paramref name="later"/> holds to the one written
    /// <paramref name="earlier"/>, each as an event writes it, whole numbers in decimal when
    /// <paramref name="whole"/>; null if it holds none of them.
    /// </summary>
    internal static Relation? Between(string earlier, string later, bool whole)
    {
        if (earlier == later)
        {
            return Relation.Same;
        }
        if (!whole)
        {
            return null;
        }
        Relation[] numeric = [Relation.Next, Relation.Previous, Relation.Negated];
        return numeric.Where(relation => Applied(relation, earlier) == later).Select(relation => (Relation?)relation).FirstOrDefault();
    }

    /// <summary>
    /// What a draw that follows one written <paramref name="earlier"/> this way is written as;
    /// null where it isn't a whole number, or the relation says nothing new, as <c>-0</c> is <c>0</c>.
    /// </summary>
    internal static string? Applied(Relation relation, string earlier)
    {
        if (relation == Relation.Same)
        {
            return earlier;
        }
        if (!BigInteger.TryParse(earlier, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number))
        {
            return null;
        }
        BigInteger? followed = relation switch
        {
            Relation.Next => number + 1,
            Relation.Previous => number - 1,
            _ => number.IsZero ? null : -number,
        };
        return followed?.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>The relation as the counterexample says it, by the earlier draw's <paramref name="name"/>: <c>a + 1</c>.</summary>
    internal static string Saying(Relation relation, string name) => relation switch
    {
        Relation.Same => name,
        Relation.Next => name + " + 1",
        Relation.Previous => name + " - 1",
        _ => "-" + name,
    };

    /// <summary>
    /// Whether the property fails as the shrunk input did every counted time the earlier draw of
    /// <paramref name="pair"/> is drawn as its simplest value, then afresh, and the later one
    /// follows it, at least half counted. A try whose later draw can't be made to follow, or that
    /// a filter rejects, isn't counted.
    /// </summary>
    private static bool Holds(Redrawing redrawing, Func<Source, object?[]> draw, Pair pair)
    {
        var stream = redrawing.Stream(Key, (pair.Earlier * pair.Count) + pair.Later);
        var counted = 0;
        for (var at = 0; at <= redrawing.Redraws; at++)
        {
            var seed = Redrawing.SeedAt(at, ref stream);
            if (Following(redrawing, draw, pair, seed) is not { } candidate)
            {
                continue;
            }
            var came = redrawing.Attempt(Source.Replay(candidate)).Came;
            if (came == Came.Passed)
            {
                return false;
            }
            counted += came == Came.Failed ? 1 : 0;
        }
        return redrawing.Enough(counted);
    }

    /// <summary>
    /// The shrunk choices with <paramref name="pair"/>'s earlier draw drawn afresh from
    /// <paramref name="seed"/>, or as its simplest value where there's none, and its later one made
    /// to follow it: a copy of the earlier draw's new choices, its last moved by a few, the first
    /// that draws the value the relation asks; null if none does.
    /// </summary>
    internal static Choice[]? Following(Redrawing redrawing, Func<Source, object?[]> draw, Pair pair, ulong? seed)
    {
        var shrunk = Source.Spanned(redrawing.Shrunk);
        draw(shrunk);
        var (from, to) = DrawAt(shrunk.Typed.Spans, pair.Earlier);
        var holed = Source.Holed(redrawing.Shrunk, [new Hole(from, to, Label.Draw, 0, seed)]);
        var earlier = Shown.Decimal(draw(holed)[pair.Earlier]);
        if (holed.Rejected is not null || Applied(pair.Relation, earlier) is not { } wanted)
        {
            return null;
        }
        return Copied(draw, holed.Typed, pair, wanted);
    }

    /// <summary>
    /// <paramref name="drawn"/> with <paramref name="pair"/>'s later draw a copy of its earlier
    /// one's choices, its last moved by a few, the first that draws <paramref name="wanted"/>;
    /// null if none does.
    /// </summary>
    private static Choice[]? Copied(Func<Source, object?[]> draw, Typed drawn, Pair pair, string wanted)
    {
        var (freshFrom, freshTo) = DrawAt(drawn.Spans, pair.Earlier);
        var (laterFrom, laterTo) = DrawAt(drawn.Spans, pair.Later);
        var fresh = drawn.Choices[freshFrom..freshTo];
        foreach (var nudge in Nudges)
        {
            if (Nudged(fresh, nudge) is not { } copy)
            {
                continue;
            }
            Choice[] candidate = [.. drawn.Choices[..laterFrom], .. copy, .. drawn.Choices[laterTo..]];
            var replay = Source.Replay(candidate);
            var made = draw(replay);
            if (replay.Rejected is null && Shown.Decimal(made[pair.Later]) == wanted)
            {
                return candidate;
            }
        }
        return null;
    }

    /// <summary>Where the property's draw at <paramref name="place"/> is in <paramref name="spans"/>.</summary>
    private static (int From, int To) DrawAt(Spans spans, int place)
    {
        var span = spans.Inside(null, Label.Draw)[place];
        return (spans.From(span), spans.To(span));
    }

    /// <summary><paramref name="choices"/> with the last moved by <paramref name="nudge"/>, if it stays within its bound; null if not, or there are none.</summary>
    internal static Choice[]? Nudged(IReadOnlyList<Choice> choices, int nudge)
    {
        if (choices.Count == 0)
        {
            return null;
        }
        var last = choices[^1];
        var moved = (Int128)last.Value + nudge;
        return moved >= 0 && moved <= last.Bound ? ChoiceLists.With(choices, choices.Count - 1, (ulong)moved) : null;
    }
}
