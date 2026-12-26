using System;
using System.Collections.Generic;
using System.Linq;

namespace Proptastic.Evaluating;

/// <summary>A label of a labelled tree: what kind of part it is, and its number or word, if any.</summary>
internal readonly record struct Label(string Kind, int Number = 0, string? Word = null)
{
    internal static readonly Label Input = new("input");

    internal static readonly Label Node = new("node");

    internal static readonly Label Empty = new("empty");

    internal static Label Colour(Colour colour) => new("colour", (int)colour);

    internal static Label Of(int number) => new("number", number);

    /// <summary>A term's or a type's constructor.</summary>
    internal static Label Constructor(string word) => new("word", 0, word);
}

/// <summary>What has a tree of labels to compare.</summary>
internal interface ILabels
{
    /// <summary>Adds its labels to <paramref name="all"/>.</summary>
    void Label(Labelled all);
}

/// <summary>
/// A labelled tree as its labels, children before parents, and for each the place of the first
/// leaf under it.
/// </summary>
internal sealed class Labelled
{
    internal List<Label> Labels { get; } = [];

    internal List<int> FirstLeaf { get; } = [];

    internal static Labelled Of(ILabels input)
    {
        var all = new Labelled();
        input.Label(all);
        return all;
    }

    /// <summary>Adds the constructor <paramref name="word"/>, over what <paramref name="parts"/> adds.</summary>
    internal void Word(string word, Action<Labelled> parts)
    {
        var from = Labels.Count;
        parts(this);
        Parent(from, Label.Constructor(word));
    }

    internal void Number(int number) => Leaf(Label.Of(number));

    internal void Leaf(Label label) => Parent(Labels.Count, label);

    internal void Parent(int firstLeaf, Label label)
    {
        Labels.Add(label);
        FirstLeaf.Add(firstLeaf);
    }

    /// <summary>
    /// The places whose subtree starts at a leaf no later place's does: the only ones whose
    /// distances have to be worked out from nothing.
    /// </summary>
    internal List<int> KeyRoots() =>
        [.. Enumerable.Range(0, Labels.Count).Where(at => !FirstLeaf.Skip(at + 1).Contains(FirstLeaf[at]))];
}

/// <summary>
/// How far apart two inputs are: the fewest labels to change, add or take out to turn one's tree
/// into the other's (Zhang and Shasha's tree edit distance, 1989), each edit costing 1.
/// </summary>
internal static class Distance
{
    /// <summary>The tree edit distance between <paramref name="one"/> and <paramref name="other"/>.</summary>
    internal static int Between(ILabels one, ILabels other)
    {
        var (a, b) = (Labelled.Of(one), Labelled.Of(other));
        var trees = new int[a.Labels.Count, b.Labels.Count];
        var bRoots = b.KeyRoots();
        foreach (var i in a.KeyRoots())
        {
            foreach (var j in bRoots)
            {
                Forests((a, i), (b, j), trees);
            }
        }
        return trees[a.Labels.Count - 1, b.Labels.Count - 1];
    }

    /// <summary>Fills in <paramref name="trees"/> for each pair of subtrees that start where those at i and j do.</summary>
    private static void Forests((Labelled Tree, int At) one, (Labelled Tree, int At) other, int[,] trees)
    {
        var (a, i) = one;
        var (b, j) = other;
        var (fromA, fromB) = (a.FirstLeaf[i], b.FirstLeaf[j]);
        var (rows, columns) = (i - fromA + 2, j - fromB + 2);
        // The distance between the first x places of one and the first y of the other.
        var forest = new int[rows, columns];
        for (var x = 0; x < rows; x++)
        {
            forest[x, 0] = x;
        }
        for (var y = 0; y < columns; y++)
        {
            forest[0, y] = y;
        }
        for (var x = 1; x < rows; x++)
        {
            for (var y = 1; y < columns; y++)
            {
                forest[x, y] = Cell((a, fromA + x - 1, fromA), (b, fromB + y - 1, fromB), (forest, trees), (x, y));
            }
        }
    }

    /// <summary>The forest distance at <paramref name="place"/>, kept as a tree distance where both are whole subtrees.</summary>
    private static int Cell((Labelled Tree, int At, int From) one, (Labelled Tree, int At, int From) other, (int[,] Forest, int[,] Trees) tables, (int X, int Y) place)
    {
        var (a, at, fromA) = one;
        var (b, to, fromB) = other;
        var (forest, trees) = tables;
        var (x, y) = place;
        var least = Math.Min(forest[x - 1, y] + 1, forest[x, y - 1] + 1);
        var whole = a.FirstLeaf[at] == fromA && b.FirstLeaf[to] == fromB;
        var kept = whole
            ? forest[x - 1, y - 1] + (a.Labels[at] == b.Labels[to] ? 0 : 1)
            : forest[a.FirstLeaf[at] - fromA, b.FirstLeaf[to] - fromB] + trees[at, to];
        var cell = Math.Min(least, kept);
        if (whole)
        {
            trees[at, to] = cell;
        }
        return cell;
    }
}
