using System;
using System.Collections.Generic;
using System.Linq;
using Proptastic.Choices;
using Proptastic.Random;
using static Proptastic.Properties;

namespace Proptastic.Tests.Shrink;

/// <summary>What a shrink came to: how many candidates it ran, the steps, the choices found, and a hash of every candidate.</summary>
internal sealed record TraceSummary(int Runs, int Steps, string Found, ulong Hash)
{
    public override string ToString() => $"{Runs} {Steps} \"{Found}\" \"{Hash:x16}\"";
}

/// <summary>The contract's shrink scenarios, each as the C# edition writes it.</summary>
internal static class SharedShrinks
{
    /// <summary>A whole number up to 1,000.</summary>
    private static Integers<uint> Smalls() => Integers<uint>().AtMost(1000);

    /// <summary>A digit.</summary>
    private static Integers<uint> Digits() => Integers<uint>().AtMost(9);

    /// <summary>Lists of <paramref name="size"/> digits.</summary>
    private static Lists<uint> DigitRows(int size) => Lists(Digits()).OfSize(size);

    /// <summary>The years 0 to 3,000, the centuries 1900, 2000 and 2100 its edges.</summary>
    private static Domain<int> Centuries() => Integers().AtLeast(0).AtMost(3_000).Edges(1_900, 2_000, 2_100);

    private static readonly (uint[] First, uint[] Second)[] EitherWayRound = [([2, 2], [1]), ([1], [2, 2]), ([], [2, 2])];

    private static readonly uint[] NineThrees = [.. Enumerable.Repeat(3u, 9)];

    /// <summary>Every scenario of the contract's traces.</summary>
    internal static Dictionary<string, Func<string, TraceSummary>> All() =>
        new[] { Group1(), Group2(), Group3(), Group4(), Group5(), Group6(), Group7() }
            .SelectMany(group => group).ToDictionary(entry => entry.Key, entry => entry.Value);

    private static Dictionary<string, Func<string, TraceSummary>> Group1() => new()
    {
        ["sum"] = start => From(Lists(Smalls()), start, items => items.Sum(item => (long)item) >= 3_500),
        ["distinct"] = start => From(Lists(Smalls()), start, items => items.Distinct().Count() >= 8),
        ["falls"] = start => From(Lists(Smalls()), start, items => items.Zip(items.Skip(1)).Any(pair => pair.First > pair.Second + 100)),
        ["first above last"] = start => From(Lists(Smalls()), start, items => items.Count >= 4 && items[0] > items[^1]),
        ["echoed"] = start => From(Lists(Digits()), start, items => items.Count >= 3 && items[0] == items[2] && items[0] > 3),
        ["evens"] = start => From(Lists(Smalls().Filter(item => item % 2 == 0)), start, items => items.Sum(item => (long)item) >= 1_101),
    };

    private static Dictionary<string, Func<string, TraceSummary>> Group2() => new()
    {
        ["two items or one"] = start => From(Lists(Smalls()), start, items => items.SequenceEqual([400u, 400u]) || items.SequenceEqual([800u])),
        ["map"] = start => From(Maps(Digits(), Smalls()), start, map => map.Values.Sum(value => (long)value) >= 1_500),
        ["in order or not"] = start => From(DigitRows(2), start, row => row.SequenceEqual([2u, 1u]) || row.SequenceEqual([1u, 2u])),
        ["only side by side"] = start => From(DigitRows(3), start, row => IsOneOf(row, [3, 2, 1], [2, 3, 1], [2, 1, 3])),
        ["uneven rows side by side"] = start => From(Lists(Lists(Digits()).OfSize(atMost: 6)), start, UnevenSideBySide),
        ["lists in a record in order or not"] = start => From(
            Domain(Lists(Digits()), Lists(Digits()), (first, second) => (first, second)), start,
            pair => EitherWayRound.Any(way => way.First.SequenceEqual(pair.first) && way.Second.SequenceEqual(pair.second))),
    };

    private static Dictionary<string, Func<string, TraceSummary>> Group3() => new()
    {
        ["fields in order or not"] = start => From(Pair(Digits(), Digits()), start, pair => pair is (2, 1) or (1, 2)),
        ["a field and the next one's"] = start => From(
            Domain(Digits(), Pair(Digits(), Digits()), (first, rest) => (first, rest.Item1, rest.Item2)), start,
            value => value is (5, 3, 0) or (3, 5, 0)),
        ["two equal"] = start => From(Triple(Digits(), Digits(), Digits()), start, value => value.Item1 == value.Item2 && value.Item1 >= 3 && value.Item3 < 5),
        ["two that differ"] = start => From(Triple(Smalls(), Smalls(), Smalls()), start, value => value.Item1 != value.Item2 && value.Item2 + value.Item3 > 900),
        ["pairs"] = start => From(Lists(Pair(Digits(), Booleans())), start, HasBoth),
        ["two or more pairs"] = start => From(Lists(Pair(Digits(), Booleans())).OfSize(atLeast: 2), start, HasBoth),
    };

    private static Dictionary<string, Func<string, TraceSummary>> Group4() => new()
    {
        ["picked size"] = start => From(Digits().FlatMap(size => DigitRows((int)size)), start, row => row.Count >= 2 && row.Any(digit => digit >= 5)),
        ["picked size that may pick no list"] = start => From(PickedSizeOrNone(), start, row => row.Any(digit => digit >= 5)),
        ["rows"] = start => From(Lists(Lists(Digits()).OfSize(atMost: 6)), start, rows => rows.Sum(row => row.Count) >= 10),
        ["long rows"] = start => From(Lists(Pair(Six(), Triple(Smalls(), Smalls(), Smalls()))), start, rows => rows.Count >= 2 && rows[1].Item1[0] > 4),
        ["nine alike, then one"] = start => From(Pair(DigitRows(9), Digits()), start,
            value => (value.Item1.SequenceEqual(NineThrees) || value.Item1.All(digit => digit == 0)) && value.Item2 == 1),
        ["two long rows or one"] = start => From(Lists(DigitRows(9)), start, rows => rows.Count is 1 or 2 && rows.All(row => row.SequenceEqual(NineThrees))),
    };

    private static Dictionary<string, Func<string, TraceSummary>> Group5() => new()
    {
        ["one of two"] = start => From(Lists(OneOf(Smalls(), Smalls().Map(small => small + 2_000))), start, items => items.Count(item => item >= 2_000) >= 2),
        ["centuries"] = start => From(Lists(Centuries()), start, years => years.Count(year => year > 0 && year % 100 == 0) >= 2),
        ["one century"] = start => From(Centuries(), start, year => year is 2_000 or 2_100),
        ["three flags"] = start => From(Lists(Booleans()).OfSize(3), start, flags => flags.Count(flag => flag) >= 2),
        ["drawn lists in order or not"] = start => TwoDraws(Lists(Digits()), start,
            (first, second) => EitherWayRound.Any(way => way.First.SequenceEqual(first) && way.Second.SequenceEqual(second))),
        ["draws in order or not"] = start => TwoDraws(Digits(), start, (first, second) => (first, second) is (2, 1) or (1, 2)),
    };

    private static Dictionary<string, Func<string, TraceSummary>> Group6() => new()
    {
        ["two flagged digits"] = start => From(Lists(Pair(Booleans(), Digits())).OfSize(2), start,
            two => two.Any(pair => pair.Item1 && pair.Item2 == 2) && two.Any(pair => !pair.Item1 && pair.Item2 == 5)),
        ["two pairs of digits"] = start => From(Lists(Pair(Digits(), Digits())).OfSize(2), start, two => two.Contains((1u, 9u)) && two.Contains((0u, 3u))),
        ["longs"] = start => From(Pair(Integers<long>(), Integers<long>()), start, value => unchecked(value.Item1 + value.Item2) % 7 == 3 && value.Item1 > value.Item2),
        ["two eights"] = start => From(Pair(DigitRows(8), DigitRows(8)), start, value => value.Item1.Any(digit => digit >= 5) && value.Item2.Any(digit => digit >= 5)),
        ["an eight with two"] = start => From(Pair(DigitRows(8), DigitRows(8)), start,
            value => value.Item1[0] >= 5 && value.Item1[7] >= 5 && value.Item2.Any(digit => digit >= 5)),
    };

    private static Dictionary<string, Func<string, TraceSummary>> Group7() => new()
    {
        ["two digits, then an eight"] = start => From(Triple(Digits(), Digits(), DigitRows(8)), start,
            value => value.Item2 >= 1 && value.Item3[0] >= 5 && value.Item3[7] >= 5),
        ["four characters"] = start => From(Strings(), start, text => text.EnumerateRunes().Count() >= 4),
        ["words that differ"] = start => From(Pair(Strings(), Strings()), start, pair => !string.Equals(pair.Item1, pair.Item2, StringComparison.Ordinal)),
        ["draws that differ"] = start => TwoDraws(Strings(), start, (first, second) => !string.Equals(first, second, StringComparison.Ordinal)),
    };

    private static Domain<(TA, TB)> Pair<TA, TB>(Domain<TA> first, Domain<TB> second) =>
        Domain(first, second, (one, two) => (one, two));

    private static Domain<(TA, TB, TC)> Triple<TA, TB, TC>(Domain<TA> first, Domain<TB> second, Domain<TC> third) =>
        Domain(first, second, third, (one, two, three) => (one, two, three));

    /// <summary>Six digits, as a record of six fields.</summary>
    private static Domain<uint[]> Six() => Domain(source =>
    {
        var record = source.Open(Label.Record);
        uint[] fields = [.. Enumerable.Range(0, 6).Select(_ => source.Draw(Digits(), Label.Field))];
        source.Close(record);
        return fields;
    });

    private static Domain<List<uint>> PickedSizeOrNone() => Digits().FlatMap(size =>
    {
        var fourOn = DigitRows((int)Math.Max(size, 4));
        return Domain(source => size < 4 ? [7u, 7u] : source.Draw(fourOn));
    });

    private static bool IsOneOf(List<uint> row, params uint[][] rows) => rows.Any(row.SequenceEqual);

    private static bool UnevenSideBySide(List<List<uint>> rows)
    {
        uint[][][] orders = [[[3], [2, 2], [1]], [[2, 2], [3], [1]], [[2, 2], [1], [3]]];
        return orders.Any(order => order.Length == rows.Count && order.Zip(rows).All(pair => pair.First.SequenceEqual(pair.Second)));
    }

    private static bool HasBoth(List<(uint, bool)> pairs) => pairs.Contains((3u, true)) && pairs.Contains((5u, false));

    /// <summary>The shrink of a property's one draw of <paramref name="domain"/>.</summary>
    private static TraceSummary From<T>(Domain<T> domain, string start, Func<T, bool> fails) =>
        Traced(source => source.Draw(domain, Label.Draw), start, fails);

    /// <summary>The shrink of a property's two draws of <paramref name="domain"/>.</summary>
    private static TraceSummary TwoDraws<T>(Domain<T> domain, string start, Func<T, T, bool> fails) =>
        Traced(source => (source.Draw(domain, Label.Draw), source.Draw(domain, Label.Draw)), start, pair => fails(pair.Item1, pair.Item2));

    /// <summary>
    /// The shrink of what <paramref name="draws"/> draws from <paramref name="start"/>, as the run
    /// shrinks it: each candidate replayed keeping its spans, failing where
    /// <paramref name="fails"/> says and no filter rejected it, and what it drew said.
    /// </summary>
    private static TraceSummary Traced<T>(Func<Source, T> draws, string start, Func<T, bool> fails)
    {
        var candidates = new List<string>();
        var first = Source.Spanned(ChoiceSequence.Parse(start).Choices);
        draws(first);
        var shrunk = Shrinker.Shrink(first.Typed, candidate =>
        {
            candidates.Add(new ChoiceSequence(candidate).ToString());
            var source = Source.Spanned(candidate);
            var value = draws(source);
            return source.Rejected is null && fails(value) ? Ran.Failing(source.Typed) : Ran.Passing(source.Drew);
        });
        return new TraceSummary(candidates.Count, shrunk.Steps, new ChoiceSequence(shrunk.Choices.Choices).ToString(),
            Streams.Fnv1a(string.Join(';', candidates)));
    }
}
