using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Proptastic.Running;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Shrink;

/// <summary>
/// The public shrinking challenge, github.com/jlink/shrinking-challenge: eleven failures that are
/// hard to shrink, each written here from its description alone, as proptastic's other editions
/// write them, and run as a test runs a property, from many seeds. Every seed's failure must end
/// at the smallest answer, the one Java, Rust and Swift end at. <c>PROPTASTIC_CHALLENGE_SEEDS=1000</c>
/// takes that many seeds, from <c>PROPTASTIC_CHALLENGE_FROM</c> on, and writes what each check's
/// failures ended at to <c>PROPTASTIC_CHALLENGE_OUT</c>, as the editions' results are measured.
/// </summary>
public class ShrinkingChallengeTests
{
    private static readonly string? Measuring = Environment.GetEnvironmentVariable("PROPTASTIC_CHALLENGE_SEEDS");

    private static readonly ulong Seeds = Measuring is { } said ? ulong.Parse(said, CultureInfo.InvariantCulture) : 50;

    private static readonly ulong From =
        Environment.GetEnvironmentVariable("PROPTASTIC_CHALLENGE_FROM") is { } from ? ulong.Parse(from, CultureInfo.InvariantCulture) : 1;

    /// <summary>
    /// What a run here leaves alone: no saved counterexample replayed, no corpus, no files, and no
    /// redraws after the shrink, so the counterexample is printed whole, and on one line.
    /// </summary>
    private static readonly Dictionary<string, string> Plain = new()
    {
        ["PROPTASTIC_REPLAY"] = "false",
        ["PROPTASTIC_CORPUS"] = "off",
        ["PROPTASTIC_EVENTS"] = "false",
        ["PROPTASTIC_REDRAWS"] = "0",
        ["COLUMNS"] = "1000",
    };

    /// <summary>How many tries a seed has to fail in, as the other editions give it.</summary>
    private const int Tries = 10_000;

    /// <summary>One seed's failure, shrunk: the counterexample it printed, and the runs its shrink took.</summary>
    private sealed record Ended(string Value, int Runs);

    /// <summary>
    /// What the property <paramref name="run"/> checks from a seed ended at, the shrunk
    /// counterexample its failure printed, for each seed whose tries found a failure.
    /// </summary>
    private static List<Ended> Ends(Action<ulong> run)
    {
        using var plain = Settings.Within(Plain);
        var runs = 0;
        using var told = ShrinkRuns.Told(took => runs = took);
        var ends = new List<Ended>();
        for (var seed = From; seed < From + Seeds; seed++)
        {
            if (Shrunk(() => run(seed)) is { } end)
            {
                ends.Add(new Ended(end, runs));
            }
        }
        return ends;
    }

    /// <summary>The shrunk counterexample <paramref name="property"/>'s failure printed, or null where it passed.</summary>
    private static string? Shrunk(Action property)
    {
        try
        {
            property();
            return null;
        }
        catch (PropertyFailedException failure)
        {
            const string Line = "shrunk counterexample: ";
            var shrunk = failure.Message.Split('\n').Select(line => line.Trim()).SingleOrDefault(line => line.StartsWith(Line, StringComparison.Ordinal));
            return shrunk?[Line.Length..] ?? failure.Message;
        }
    }

    /// <summary>Fails the check where <paramref name="failing"/> says the challenge's property doesn't hold.</summary>
    private static void Holds(bool failing) => Assert.False(failing);

    /// <summary>
    /// Holds that every seed's failure ended at <paramref name="smallest"/>, or, where a person
    /// measures, writes what they ended at.
    /// </summary>
    private static void Every(string name, string smallest, List<Ended> ends)
    {
        if (Measuring is not null)
        {
            Said(name, smallest, ends);
            return;
        }
        Assert.Equal(Enumerable.Repeat(smallest, (int)Seeds), ends.Select(end => end.Value));
    }

    private static void Said(string name, string smallest, List<Ended> ends)
    {
        var counts = ends.GroupBy(end => end.Value).OrderByDescending(group => group.Count()).ToList();
        var runs = FormattableString.Invariant($"{ends.Average(end => end.Runs):F0} runs, {ends.Max(end => end.Runs)} at most");
        var lines = new List<string>
        {
            $"{name}: {ends.Count} failures, {counts.Count} ways to end, {ends.Count(end => end.Value == smallest)} at the smallest, {runs}",
            $"  smallest: {smallest}",
        };
        lines.AddRange(counts.Take(5).Select(group => $"  {group.Count()}  {group.Key}"));
        var file = Environment.GetEnvironmentVariable("PROPTASTIC_CHALLENGE_OUT") ?? Path.Combine(Path.GetTempPath(), "proptastic-challenge.txt");
        File.AppendAllLines(file, lines);
    }

    /// <summary>A list's sum as a 16-bit number, wrapping as the challenge's shorts wrap.</summary>
    private static short Sum(IEnumerable<short> list) => list.Aggregate((short)0, (sum, each) => unchecked((short)(sum + each)));

    [Fact]
    public void Bound5()
    {
        var shorts = Lists(Integers<short>());
        Every(
            "bound5",
            "a = [], b = [], c = [], d = [-1], e = [-32768]",
            Ends(seed => ForAll(shorts, shorts, shorts, shorts, shorts).Seed(seed).Tries(Tries).Check(
                (a, b, c, d, e) =>
                {
                    List<short> sums = [Sum(a), Sum(b), Sum(c), Sum(d), Sum(e)];
                    Holds(sums.All(sum => sum < 256) && Sum(sums) >= 5 * 256);
                },
                test: "bound5")));
    }

    /// <summary>A number, or two expressions added or divided.</summary>
    private abstract record Exp
    {
        /// <summary>Its value, null where it divides by 0.</summary>
        internal abstract int? Value { get; }

        internal abstract bool DividesByALiteral0 { get; }

        internal static Exp Drawn(Source source, int depth)
        {
            var kind = depth == 0 ? 0 : source.Draw(Integers().AtLeast(0).AtMost(2));
            if (kind == 0)
            {
                return new Number(source.Draw(Integers()));
            }
            var left = Drawn(source, depth - 1);
            var right = Drawn(source, depth - 1);
            return kind == 1 ? new Add(left, right) : new Divide(left, right);
        }
    }

    private sealed record Number(int Of) : Exp
    {
        internal override int? Value => Of;

        internal override bool DividesByALiteral0 => false;
    }

    private sealed record Add(Exp Left, Exp Right) : Exp
    {
        internal override int? Value => Left.Value is { } left && Right.Value is { } right ? unchecked(left + right) : null;

        internal override bool DividesByALiteral0 => Left.DividesByALiteral0 || Right.DividesByALiteral0;
    }

    private sealed record Divide(Exp Left, Exp Right) : Exp
    {
        internal override int? Value =>
            Left.Value is { } left && Right.Value is { } right && right != 0 ? (right == -1 ? unchecked(-left) : left / right) : null;

        internal override bool DividesByALiteral0 => Right == new Number(0) || Left.DividesByALiteral0 || Right.DividesByALiteral0;
    }

    [Fact]
    public void Calculator()
    {
        var exps = Domain(source => Exp.Drawn(source, 4));
        Every(
            "calculator",
            "exp = Divide { Left = Number { Of = 0 }, Right = Add { Left = Number { Of = 0 }, Right = Number { Of = 0 } } }",
            Ends(seed => ForAll(exps).Seed(seed).Tries(Tries).Check(exp => Holds(!exp.DividesByALiteral0 && exp.Value is null), test: "calculator")));
    }

    [Fact]
    public void Coupling()
    {
        var indexes = Lists(Integers().AtLeast(0).AtMost(10));
        Every(
            "coupling",
            "list = [1, 0]",
            Ends(seed => ForAll(indexes).Seed(seed).Tries(Tries).Check(
                list => Holds(list.All(index => index < list.Count) && Enumerable.Range(0, list.Count).Any(at => list[at] != at && list[list[at]] == at)),
                test: "coupling")));
    }

    [Fact]
    public void Deletion()
    {
        Every(
            "deletion",
            "list = [0, 0], number = 0",
            Ends(seed => ForAll(Lists(Integers()), Integers()).Seed(seed).Tries(Tries).Check(
                (list, number) =>
                {
                    var left = list.ToList();
                    left.Remove(number);
                    Holds(left.Contains(number));
                },
                test: "deletion")));
    }

    private static List<Ended> Differences(string name, Func<int, int, bool> fails)
    {
        var positive = Integers().AtLeast(1);
        return Ends(seed => ForAll(positive, positive).Seed(seed).Tries(Tries).Check((a, b) => Holds(fails(a, b)), test: name));
    }

    [Fact]
    public void Difference()
    {
        Every("difference 1", "a = 10, b = 10", Differences("difference 1", (a, b) => a >= 10 && Math.Abs(a - b) == 0));
        Every("difference 2", "a = 10, b = 6", Differences("difference 2", (a, b) => a >= 10 && Math.Abs(a - b) is >= 1 and <= 4));
        Every("difference 3", "a = 10, b = 9", Differences("difference 3", (a, b) => a >= 10 && Math.Abs(a - b) == 1));
    }

    [Fact]
    public void Distinct()
    {
        Every(
            "distinct",
            "list = [0, 1, -1]",
            Ends(seed => ForAll(Lists(Integers())).Seed(seed).Tries(Tries).Check(list => Holds(list.Distinct().Count() >= 3), test: "distinct")));
    }

    [Fact]
    public void LargeUnionList()
    {
        Every(
            "large union list",
            "lists = [[0, 1, -1, 2, -2]]",
            Ends(seed => ForAll(Lists(Lists(Integers()))).Seed(seed).Tries(Tries).Check(
                lists => Holds(lists.SelectMany(list => list).Distinct().Count() > 4),
                test: "large union list")));
    }

    [Fact]
    public void LengthList()
    {
        var sized = Integers().AtLeast(1).AtMost(100).FlatMap(length => Lists(Integers().AtLeast(0).AtMost(1000)).OfSize(length));
        Every(
            "length list",
            "list = [900]",
            Ends(seed => ForAll(sized).Seed(seed).Tries(Tries).Check(list => Holds(list.Any(number => number >= 900)), test: "length list")));
    }

    [Fact]
    public void NestedLists()
    {
        Every(
            "nested lists",
            "lists = [[0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0]]",
            Ends(seed => ForAll(Lists(Lists(Integers()))).Seed(seed).Tries(Tries).Check(
                lists => Holds(lists.Sum(list => list.Count) > 10),
                test: "nested lists")));
    }

    [Fact]
    public void Reverse()
    {
        Every(
            "reverse",
            "list = [0, 1]",
            Ends(seed => ForAll(Lists(Integers())).Seed(seed).Tries(Tries).Check(
                list => Holds(!list.AsEnumerable().Reverse().SequenceEqual(list)),
                test: "reverse")));
    }

    /// <summary>A heap of numbers, each at most those below it.</summary>
    private sealed record Heap(int Top, Heap? Left, Heap? Right)
    {
        internal static Heap? Drawn(Source source, int least, int depth)
        {
            if (depth == 0 || !source.Flag(0.5))
            {
                return null;
            }
            var top = source.Draw(Integers().AtLeast(least));
            var left = Drawn(source, top, depth - 1);
            return new Heap(top, left, Drawn(source, top, depth - 1));
        }

        internal static Heap? Merged(Heap? one, Heap? other) =>
            one is null ? other
            : other is null ? one
            : one.Top <= other.Top ? new Heap(one.Top, Merged(one.Right, other), one.Left)
            : new Heap(other.Top, Merged(other.Right, one), other.Left);

        /// <summary>Every number in the heap, in no order: the right side before the left.</summary>
        internal static IEnumerable<int> Numbers(Heap? heap) =>
            heap is null ? [] : [heap.Top, .. Numbers(heap.Right), .. Numbers(heap.Left)];

        /// <summary>The heap's numbers, wrong: only the top is taken in order.</summary>
        internal List<int> WronglySorted() => [Top, .. Numbers(Merged(Left, Right))];
    }

    [Fact]
    public void WrongHeap()
    {
        var heaps = Domain(source => Heap.Drawn(source, 0, 6));
        Every(
            "wrong heap",
            "heap = Heap { Top = 0, Left = null, Right = Heap { Top = 0, Left = Heap { Top = 0, Left = null, Right = null }, "
                + "Right = Heap { Top = 1, Left = null, Right = null } } }",
            Ends(seed => ForAll(heaps).Seed(seed).Tries(Tries).Check(
                heap => Holds(heap is not null && !heap.WronglySorted().SequenceEqual(heap.WronglySorted().Order())),
                test: "wrong heap")));
    }
}
