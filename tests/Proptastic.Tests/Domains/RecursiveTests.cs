using System;
using System.Collections.Generic;
using System.Linq;
using Proptastic.Choices;
using Xunit;
using static Proptastic.Properties;
using static Proptastic.Tests.Contract.Contract;

namespace Proptastic.Tests.Domains;

/// <summary>Values that hold others like them, and the shrink that changes their shape (decision 207).</summary>
public class RecursiveTests
{
    /// <summary>A sum of numbers, or a number.</summary>
    private abstract record Expr
    {
        internal abstract int Depth { get; }

        internal abstract bool Holds(int wanted);
    }

    private sealed record Number(int Value) : Expr
    {
        internal override int Depth => 0;

        internal override bool Holds(int wanted) => Value == wanted;
    }

    private sealed record Add(Expr Left, Expr Right) : Expr
    {
        internal override int Depth => 1 + Math.Max(Left.Depth, Right.Depth);

        internal override bool Holds(int wanted) => Left.Holds(wanted) || Right.Holds(wanted);
    }

    private static Domain<Expr> Exprs() =>
        Recursion.Of(Integers().Map(Expr (value) => new Number(value)), inner => Domain(inner, inner, Expr (left, right) => new Add(left, right)));

    /// <summary>A node of a red-black tree.</summary>
    private sealed record Node(bool Red, int Key, Node[] Branches)
    {
        internal int Size => 1 + Branches.Sum(each => each.Size);

        internal bool Has(int wanted) => Key == wanted || Branches.Any(each => each.Has(wanted));

        /// <summary>Whether <paramref name="wanted"/> is somewhere below a red node.</summary>
        internal bool BelowRed(int wanted) => Branches.Any(each => (Red && each.Has(wanted)) || each.BelowRed(wanted));

        internal IEnumerable<int> Keys =>
            Branches.Where(each => each.Key < Key).SelectMany(each => each.Keys).Append(Key)
                .Concat(Branches.Where(each => each.Key > Key).SelectMany(each => each.Keys));

        internal bool RedBelowRed => Branches.Any(each => (Red && each.Red) || each.RedBelowRed);
    }

    /// <summary>What a branch is told: its keys, the black nodes on every way down, and whether it may be red.</summary>
    private sealed record Told(int Low, int High, int Black, bool MayBeRed);

    /// <summary>A red-black tree, or none, up to three black nodes high, as <c>shrinks.recursive</c> in the contract says it's drawn.</summary>
    private static Domain<Node?> Balanced() =>
        Integers().AtLeast(0).AtMost(3).FlatMap(height =>
            Recursion.From<Told, Node?>(new Told(-1000, 1000, height, false), (told, inner) => Domain(source => Branch(source, told, inner))));

    private static Node? Branch(Source source, Told told, Func<Told, Domain<Node?>> inner)
    {
        static int Room(int black) => (1 << black) - 1;
        var (low, high) = (told.Low, told.High);
        var fits = low + Room(told.Black) <= high - Room(told.Black);
        var red = told.MayBeRed && fits && source.Draw(Booleans());
        if (!red && told.Black == 0)
        {
            return null;
        }
        var black = red ? told.Black : told.Black - 1;
        var key = source.Draw(Integers().AtLeast(low + Room(black)).AtMost(high - Room(black)));
        // No keys left are a range of one, where the height is 0 and none is drawn.
        Told Below(int lowest, int highest) => new(Math.Min(lowest, highest), highest, black, !red && lowest <= highest);
        var left = source.Draw(inner(Below(low, key - 1)));
        var right = source.Draw(inner(Below(key + 1, high)));
        return new Node(red, key, [.. new[] { left, right }.OfType<Node>()]);
    }

    private static Domain<(Node? Tree, int Key)> Asked() => Domain(Balanced(), Integers(), (tree, key) => (tree, key));

    /// <summary>A key two levels below the top, under a red node: a tree one level lower has one only if another node turns red, and then holds other keys.</summary>
    private static bool IsBelowRed((Node? Tree, int Key) asked) => asked.Tree is { } tree && tree.Size >= 5 && tree.BelowRed(asked.Key);

    /// <summary>What <paramref name="start"/> shrinks to where <paramref name="fails"/> says, as a run shrinks it.</summary>
    private static Shrunk Shrunk<T>(Domain<T> domain, IReadOnlyList<Choice> start, Func<T, bool> fails)
    {
        Ran Run(Source source) => fails(source.Draw(domain, Label.Draw)) ? Ran.Failing(source.Typed) : Ran.Passing(source.Typed);
        var first = Run(Source.Spanned(start));
        Assert.True(first.Failed);
        return Shrinker.ShrinkRelated(first.Drawn!, candidate => Run(Source.Spanned(candidate)), branched: tree => Run(Source.Branched(tree)));
    }

    /// <summary>What the first failure of each of 20 seeds shrinks to.</summary>
    private static List<T> FromSeeds<T>(Domain<T> domain, Func<T, bool> fails)
    {
        var ends = new List<T>();
        for (ulong seed = 0; seed < 20; seed++)
        {
            var found = Enumerable.Range(0, 100_000).Select(each => Source.Random((seed * 100_000) + (ulong)each))
                .First(source => fails(source.Draw(domain)));
            var ended = Shrunk(domain, found.Choices.Choices, fails);
            ends.Add(Source.Replay(ended.Choices.Choices).Draw(domain));
        }
        return ends;
    }

    private static List<T> Sampled<T>(Domain<T> domain, int count) =>
        [.. Enumerable.Range(0, count).Select(each => Source.Random(7_000 + (ulong)each).Draw(domain))];

    [Fact]
    public void A_leaf_is_the_simplest_and_a_branch_holds_more()
    {
        Assert.Equal(new Number(0), Source.Replay(ChoiceSequence.Parse("0/1 0/9").Choices).Draw(Exprs()));
        Assert.Equal(new Add(new Number(-1), new Number(1)), Source.Replay(ChoiceSequence.Parse("1/1 0/1 2/9 0/1 1/9").Choices).Draw(Exprs()));
    }

    [Fact]
    public void Every_depth_up_to_four_is_drawn_and_none_below()
    {
        Assert.Equal([0, 1, 2, 3, 4], Sampled(Exprs(), 2_000).Select(expr => expr.Depth).Distinct().Order());
    }

    /// <summary>Three in four hold others at the top, so of the 4,000 one in four is a leaf.</summary>
    [Fact]
    public void A_value_goes_on_less_often_the_deeper_it_is()
    {
        Assert.InRange(Sampled(Exprs(), 4_000).Count(expr => expr.Depth == 0), 900, 1_100);
    }

    [Fact]
    public void A_list_of_branches_stays_small()
    {
        var leaves = Recursion.Of(Integers().Map(_ => 1), inner => Lists(inner).Map(each => each.Sum()));
        Assert.InRange(Sampled(leaves, 1_000).Sum(), 5_000, 200_000);
    }

    [Fact]
    public void A_leaf_with_no_values_is_refused()
    {
        var empty = Integers().AtLeast(10).AtMost(1);
        Assert.NotNull(empty.Refusal);
        Assert.Equal(empty.Refusal, Recursion.Of(empty, inner => inner).Refusal);
        Assert.Equal(empty.Refusal, Recursion.Of(Integers(), _ => empty).Refusal);
        Assert.Null(Exprs().Refusal);
    }

    [Fact]
    public void Each_branch_is_told_what_it_may_be()
    {
        var trees = Sampled(Balanced(), 500).OfType<Node>().ToList();
        Assert.All(trees, tree => Assert.True(tree.Keys.Zip(tree.Keys.Skip(1)).All(pair => pair.First < pair.Second)));
        Assert.All(trees, tree => Assert.False(tree.RedBelowRed));
        Assert.Contains(trees, tree => tree.Size > 7);
    }

    /// <summary><paramref name="depth"/> branches, each in the last, and how deep the last is.</summary>
    private static Domain<int> Nested(int depth) =>
        Recursion.From<int, int>(0, (told, inner) => Domain(source => told == depth ? told : source.Draw(inner(told + 1))));

    [Fact]
    public void A_rule_may_go_99_branches_deep_and_no_further()
    {
        Assert.Equal(99, Source.Replay([]).Draw(Nested(99)));
        var refused = Assert.Throws<ArgumentException>(() => Source.Replay([]).Draw(Nested(100)));
        Assert.Equal(
            "proptastic: Recursive() went 100 branches deep, and was told 100 there: draw a value with no branches once what it's told runs out.",
            refused.Message);
    }

    [Fact]
    public void A_sum_shrinks_to_the_branch_that_fails()
    {
        Assert.Equal([new Number(7)], FromSeeds(Exprs(), sum => sum.Holds(7)).Distinct());
    }

    [Fact]
    public void A_balanced_tree_shrinks_to_the_lowest_that_fails()
    {
        Assert.Equal([5], FromSeeds(Asked(), IsBelowRed).Select(ended => ended.Tree?.Size).Distinct());
    }

    /// <summary>The contract's own shrinks of the same failure, which every edition's test holds to.</summary>
    [Fact]
    public void A_shrink_is_every_editions_shrink()
    {
        var shrinks = Section("shrinks", "recursive", "shrinks").AsArray();
        Assert.NotEmpty(shrinks);
        foreach (var each in shrinks)
        {
            var ended = Shrunk(Asked(), ChoiceSequence.Parse((string)each!["from"]!).Choices, IsBelowRed);
            Assert.Equal(
                ((string)each["found"]!, (int)each["runs"]!, (int)each["steps"]!),
                (new ChoiceSequence(ended.Choices.Choices).Text, ended.Runs, ended.Steps));
        }
    }
}
