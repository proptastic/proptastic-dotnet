using System;

namespace Proptastic.Evaluating;

/// <summary>
/// Binary search trees, and the eight bugs of "How to Specify It!", each as its prose says but
/// for <c>insert_2</c>: see <see cref="Insert"/>.
/// </summary>
internal static class Bst
{
    /// <summary>
    /// <paramref name="tree"/> with the value at the key. The prose's second bug inserts a
    /// duplicate, which would also break the trees' order. The paper has no task where
    /// <c>insert_2</c> does, and its answers fail only where a key above a node's is taken for the
    /// node's own, so that is the bug here.
    /// </summary>
    internal static Tree Insert(string bug, (int Key, int Value) entry, Tree tree)
    {
        if (tree.IsEmpty || bug == "insert_1")
        {
            return Tree.Node(Tree.E, entry, Tree.E);
        }
        var (key, value) = entry;
        if (key < tree.Key)
        {
            return Tree.Node(Insert(bug, entry, tree.Left), tree.Entry, tree.Right);
        }
        if (key > tree.Key && bug != "insert_2")
        {
            return Tree.Node(tree.Left, tree.Entry, Insert(bug, entry, tree.Right));
        }
        if (key == tree.Key && bug == "insert_3")
        {
            return tree;
        }
        return Tree.Node(tree.Left, (tree.Key, value), tree.Right);
    }

    internal static Tree Delete(string bug, int key, Tree tree)
    {
        if (tree.IsEmpty)
        {
            return Tree.E;
        }
        if (key == tree.Key)
        {
            return Join(tree.Left, tree.Right);
        }
        var left = (key < tree.Key) != (bug == "delete_5");
        var rest = Delete(bug, key, left ? tree.Left : tree.Right);
        return bug == "delete_4" ? rest
            : left ? Tree.Node(rest, tree.Entry, tree.Right)
            : Tree.Node(tree.Left, tree.Entry, rest);
    }

    /// <summary>Two trees as one, every key of the first below the second's.</summary>
    private static Tree Join(Tree left, Tree right)
    {
        if (left.IsEmpty)
        {
            return right;
        }
        if (right.IsEmpty)
        {
            return left;
        }
        var middle = Join(left.Right, right.Left);
        return Tree.Node(left.Left, left.Entry, Tree.Node(middle, right.Entry, right.Right));
    }

    /// <summary>Both trees' entries, the first's value where both have a key.</summary>
    internal static Tree Union(string bug, Tree one, Tree other)
    {
        if (one.IsEmpty)
        {
            return other;
        }
        if (other.IsEmpty)
        {
            return one;
        }
        var order = one.Key.CompareTo(other.Key);
        return (bug, order) switch
        {
            ("union_6", _) => AFirst(bug, one, other),
            ("union_7", < 0) => AFirst(bug, one, other),
            ("union_8", < 0) => Union8(one, other),
            ("union_7" or "union_8", > 0) => Union(bug, other, one),
            _ => Tree.Node(
                Union(bug, one.Left, Beyond(one.Key, -1, other)),
                one.Entry,
                Union(bug, one.Right, Beyond(one.Key, 1, other))),
        };
    }

    /// <summary>The first tree's top over its left, then the rest: the second's left joined to the first's right.</summary>
    private static Tree AFirst(string bug, Tree a, Tree b)
    {
        var rest = Tree.Node(Union(bug, a.Right, b.Left), b.Entry, b.Right);
        return Tree.Node(a.Left, a.Entry, rest);
    }

    private static Tree Union8(Tree a, Tree b)
    {
        const string Bug = "union_8";
        var above = Tree.Node(Beyond(a.Key, 1, b.Left), b.Entry, b.Right);
        var left = Union(Bug, a.Left, Beyond(a.Key, -1, b.Left));
        return Tree.Node(left, a.Entry, Union(Bug, a.Right, above));
    }

    /// <summary>The part of <paramref name="tree"/> on one <paramref name="side"/> of <paramref name="key"/>: -1 below, 1 above.</summary>
    private static Tree Beyond(int key, int side, Tree tree)
    {
        if (tree.IsEmpty)
        {
            return Tree.E;
        }
        var (left, right) = (Beyond(key, side, tree.Left), Beyond(key, side, tree.Right));
        var at = tree.Key.CompareTo(key);
        return Math.Sign(at) == side ? Tree.Node(left, tree.Entry, right)
            : at < 0 ? right
            : at > 0 ? left
            : side < 0 ? left
            : right;
    }
}
