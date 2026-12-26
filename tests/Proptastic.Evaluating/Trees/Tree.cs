using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Proptastic.Evaluating;

internal enum Colour
{
    Red,
    Black,
}

/// <summary>
/// The trees the benchmark's programs keep: keys and values in order, each node with a colour in
/// a red-black tree and none in a search tree. Read from the paper's notation, and printed in it.
/// Its hash is kept, as the searches build millions.
/// </summary>
internal sealed class Tree : IEquatable<Tree>
{
    /// <summary>The empty tree.</summary>
    internal static readonly Tree E = new(null, null!, 0, 0, null!);

    private readonly int hash;

    private Tree(Colour? colour, Tree left, int key, int value, Tree right)
    {
        Colour = colour;
        Left = left;
        Key = key;
        Value = value;
        Right = right;
        hash = left is null ? 0 : HashCode.Combine(colour, left.hash, key, value, right.hash);
    }

    internal Colour? Colour { get; }

    internal Tree Left { get; }

    internal int Key { get; }

    internal int Value { get; }

    internal Tree Right { get; }

    internal bool IsEmpty => ReferenceEquals(this, E);

    internal (int Key, int Value) Entry => (Key, Value);

    /// <summary>A node of a search tree.</summary>
    internal static Tree Node(Tree left, (int Key, int Value) entry, Tree right) => Coloured(null, left, entry, right);

    internal static Tree Coloured(Colour? colour, Tree left, (int Key, int Value) entry, Tree right) =>
        new(colour, left, entry.Key, entry.Value, right);

    internal int? Get(int key)
    {
        var at = this;
        while (!at.IsEmpty)
        {
            if (key == at.Key)
            {
                return at.Value;
            }
            at = key < at.Key ? at.Left : at.Right;
        }
        return null;
    }

    /// <summary>The entries, left to right.</summary>
    internal List<(int Key, int Value)> Entries()
    {
        var all = new List<(int Key, int Value)>();
        Gather(all);
        return all;
    }

    private void Gather(List<(int Key, int Value)> all)
    {
        if (!IsEmpty)
        {
            Left.Gather(all);
            all.Add(Entry);
            Right.Gather(all);
        }
    }

    /// <summary>Whether every key is above the ones to its left: the order holds in each subtree exactly where it holds in the whole.</summary>
    internal bool InOrder()
    {
        var entries = Entries();
        return Enumerable.Range(1, Math.Max(0, entries.Count - 1)).All(at => entries[at - 1].Key < entries[at].Key);
    }

    public bool Equals(Tree? other) =>
        other is not null && (ReferenceEquals(this, other)
            || (hash == other.hash && !IsEmpty && !other.IsEmpty && Colour == other.Colour && Key == other.Key
                && Value == other.Value && Left.Equals(other.Left) && Right.Equals(other.Right)));

    public override bool Equals(object? obj) => Equals(obj as Tree);

    public override int GetHashCode() => hash;

    /// <summary>As the paper prints one: <c>(T (B) (E) 0 0 (E))</c>, a search tree's with no colour.</summary>
    public override string ToString()
    {
        if (IsEmpty)
        {
            return "(E)";
        }
        var colour = Colour switch
        {
            null => "",
            Evaluating.Colour.Red => "(R) ",
            _ => "(B) ",
        };
        return string.Create(CultureInfo.InvariantCulture, $"(T {colour}{Left} {Key} {Value} {Right})");
    }

    /// <summary>Adds its labels to <paramref name="all"/>.</summary>
    internal void Label(Labelled all)
    {
        if (IsEmpty)
        {
            all.Leaf(Evaluating.Label.Empty);
            return;
        }
        var from = all.Labels.Count;
        if (Colour is { } colour)
        {
            all.Leaf(Evaluating.Label.Colour(colour));
        }
        Left.Label(all);
        all.Number(Key);
        all.Number(Value);
        Right.Label(all);
        all.Parent(from, Evaluating.Label.Node);
    }
}

/// <summary>What a property is given: its trees, then its numbers.</summary>
internal sealed class TreeInput(IReadOnlyList<Tree> trees, IReadOnlyList<int> ints) : IEquatable<TreeInput>, ILabels
{
    internal IReadOnlyList<Tree> Trees { get; } = trees;

    internal IReadOnlyList<int> Ints { get; } = ints;

    /// <summary>The input the paper prints as <paramref name="text"/>.</summary>
    internal static TreeInput Read(string text)
    {
        var spaced = text.Replace("(", " ( ", StringComparison.Ordinal).Replace(")", " ) ", StringComparison.Ordinal).Replace(",", " ", StringComparison.Ordinal);
        var words = new Queue<string>(spaced.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        // A property of one tree alone prints it bare; any other prints a tuple.
        if (!text.StartsWith("(T", StringComparison.Ordinal))
        {
            words.Dequeue();
        }
        var (trees, ints) = (new List<Tree>(), new List<int>());
        while (words.Count > 0 && words.Peek() != ")")
        {
            if (words.Peek() == "(")
            {
                trees.Add(ReadTree(words));
            }
            else
            {
                ints.Add(int.Parse(words.Dequeue(), CultureInfo.InvariantCulture));
            }
        }
        return new(trees, ints);
    }

    private static Tree ReadTree(Queue<string> words)
    {
        Expect(words, "(");
        Tree tree;
        if (words.Peek() == "E")
        {
            words.Dequeue();
            tree = Tree.E;
        }
        else
        {
            words.Dequeue();
            var colour = ReadColour(words);
            var left = ReadTree(words);
            var key = int.Parse(words.Dequeue(), CultureInfo.InvariantCulture);
            var value = int.Parse(words.Dequeue(), CultureInfo.InvariantCulture);
            tree = Tree.Coloured(colour, left, (key, value), ReadTree(words));
        }
        Expect(words, ")");
        return tree;
    }

    private static Colour? ReadColour(Queue<string> words)
    {
        var ahead = words.Take(3).ToArray();
        Colour? colour = ahead[1] switch
        {
            "R" => Colour.Red,
            "B" => Colour.Black,
            _ => null,
        };
        if (colour is not null)
        {
            words.Dequeue();
            words.Dequeue();
            words.Dequeue();
        }
        return colour;
    }

    private static void Expect(Queue<string> words, string word)
    {
        if (words.Dequeue() != word)
        {
            throw new FormatException($"expected {word}");
        }
    }

    public bool Equals(TreeInput? other) =>
        other is not null && Trees.SequenceEqual(other.Trees) && Ints.SequenceEqual(other.Ints);

    public override bool Equals(object? obj) => Equals(obj as TreeInput);

    public override int GetHashCode() =>
        Trees.Aggregate(Ints.Aggregate(17, HashCode.Combine), (hash, tree) => HashCode.Combine(hash, tree));

    public override string ToString()
    {
        var parts = Trees.Select(tree => tree.ToString()).Concat(Ints.Select(n => n.ToString(CultureInfo.InvariantCulture))).ToList();
        return parts.Count == 1 ? parts[0] : $"({string.Join(",", parts)})";
    }

    public void Label(Labelled all)
    {
        foreach (var tree in Trees)
        {
            tree.Label(all);
        }
        foreach (var n in Ints)
        {
            all.Number(n);
        }
        all.Parent(0, Evaluating.Label.Input);
    }
}
