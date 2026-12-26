namespace Proptastic.Evaluating;

/// <summary>
/// Red-black trees: Okasaki's insert, and the delete Kahrs gave it, each written from its
/// description, with a bug planted in one place at a time. The bugs are the paper's by name; what
/// each does is worked out from its name and the answers the paper prints. A delete gives null
/// where a bug left a tree a shape rebalancing has no case for.
/// </summary>
internal static class Rbt
{
    private static Tree Red(Tree left, (int Key, int Value) entry, Tree right) => Tree.Coloured(Colour.Red, left, entry, right);

    private static Tree Black(Tree left, (int Key, int Value) entry, Tree right) => Tree.Coloured(Colour.Black, left, entry, right);

    /// <summary><paramref name="wrong"/> where the bug planted is <paramref name="named"/>, else <paramref name="right"/>.</summary>
    private static Colour Miscoloured(string bug, string named, Colour right, Colour wrong) => bug == named ? wrong : right;

    /// <summary>The tree, if it's a node of <paramref name="colour"/>.</summary>
    internal static Tree? Is(this Tree tree, Colour colour) => !tree.IsEmpty && tree.Colour == colour ? tree : null;

    private static Tree Painted(this Tree tree, Colour colour) =>
        tree.IsEmpty ? Tree.E : Tree.Coloured(colour, tree.Left, tree.Entry, tree.Right);

    /// <summary>
    /// Whether this is a red-black tree: in order, its top black, no red node under a red one,
    /// and as many black nodes on every way down.
    /// </summary>
    internal static bool Balanced(Tree tree) => tree.Is(Colour.Red) is null && tree.InOrder() && Height(tree) is not null;

    /// <summary>How many black nodes are on each way down, if as many are on all, and no red node is under a red one.</summary>
    internal static int? Height(Tree tree)
    {
        if (tree.IsEmpty)
        {
            return 0;
        }
        if (Height(tree.Left) is not { } left || Height(tree.Right) is not { } right)
        {
            return null;
        }
        var isRed = tree.Colour == Colour.Red;
        var redBelow = tree.Left.Is(Colour.Red) is not null || tree.Right.Is(Colour.Red) is not null;
        return left == right && !(isRed && redBelow) ? left + (isRed ? 0 : 1) : null;
    }

    internal static Tree Insert(string bug, (int Key, int Value) entry, Tree tree) =>
        bug == "insert_1" ? Black(Tree.E, entry, Tree.E) : Grown(bug, entry, tree).Painted(Colour.Black);

    /// <summary><paramref name="tree"/> with the entry in it, its top perhaps red over a red node.</summary>
    private static Tree Grown(string bug, (int Key, int Value) entry, Tree tree)
    {
        if (tree.IsEmpty)
        {
            return Tree.Coloured(Miscoloured(bug, "miscolor_insert", Colour.Red, Colour.Black), Tree.E, entry, Tree.E);
        }
        var isRed = tree.Colour == Colour.Red;
        if (entry.Key < tree.Key)
        {
            var more = Grown(bug, entry, tree.Left);
            return isRed ? Red(more, tree.Entry, tree.Right)
                : bug == "no_balance_insert_1" ? Black(more, tree.Entry, tree.Right)
                : Balance(bug, more, tree.Entry, tree.Right);
        }
        if (entry.Key > tree.Key)
        {
            return GrownRight(bug, entry, tree, isRed);
        }
        return bug == "insert_3" ? tree : Tree.Coloured(tree.Colour, tree.Left, entry, tree.Right);
    }

    private static Tree GrownRight(string bug, (int Key, int Value) entry, Tree tree, bool isRed)
    {
        if (bug == "insert_2")
        {
            return Tree.Coloured(tree.Colour, tree.Left, (tree.Key, entry.Value), tree.Right);
        }
        // The printed answer needs more than no rebalancing: the branch's top is black too, as
        // when the whole insert goes on there, not its inner step.
        return isRed ? Red(tree.Left, tree.Entry, Grown(bug, entry, tree.Right))
            : bug == "no_balance_insert_2" ? Black(tree.Left, tree.Entry, Insert(bug, entry, tree.Right))
            : Balance(bug, tree.Left, tree.Entry, Grown(bug, entry, tree.Right));
    }

    /// <summary>
    /// A black node over the branches, or, where one of them is a red node over a red one, the
    /// three nodes as a red one over two black. The swaps are planted in the first case.
    /// </summary>
    private static Tree Balance(string bug, Tree left, (int Key, int Value) z, Tree right)
    {
        if (left.Is(Colour.Red) is { } y)
        {
            if (y.Left.Is(Colour.Red) is { } x)
            {
                var (a, b, c, d) = (x.Left, x.Right, y.Right, right);
                (b, c) = bug == "swap_bc" ? (c, b) : (b, c);
                (c, d) = bug == "swap_cd" ? (d, c) : (c, d);
                return Red(Black(a, x.Entry, b), y.Entry, Black(c, z, d));
            }
            if (y.Right.Is(Colour.Red) is { } inner)
            {
                return Red(Black(y.Left, y.Entry, inner.Left), inner.Entry, Black(inner.Right, z, right));
            }
        }
        return BalanceRight(left, z, right);
    }

    private static Tree BalanceRight(Tree left, (int Key, int Value) z, Tree right)
    {
        if (right.Is(Colour.Red) is { } y)
        {
            if (y.Left.Is(Colour.Red) is { } x)
            {
                return Red(Black(left, z, x.Left), x.Entry, Black(x.Right, y.Entry, y.Right));
            }
            if (y.Right.Is(Colour.Red) is { } outer)
            {
                return Red(Black(left, z, y.Left), y.Entry, Black(outer.Left, outer.Entry, outer.Right));
            }
        }
        return Black(left, z, right);
    }

    /// <summary><paramref name="tree"/> without the key; null where a bug left it a shape rebalancing has no case for.</summary>
    internal static Tree? Delete(string bug, int key, Tree tree) =>
        Without(bug, key, tree)?.Painted(bug == "miscolor_delete" ? Colour.Red : Colour.Black);

    /// <summary><paramref name="tree"/> without the key, one black node less deep where its top was black.</summary>
    private static Tree? Without(string bug, int key, Tree tree)
    {
        if (tree.IsEmpty)
        {
            return Tree.E;
        }
        if (key == tree.Key)
        {
            return Join(bug, tree.Left, tree.Right);
        }
        var less = (key < tree.Key) != (bug == "delete_5");
        if (Without(bug, key, less ? tree.Left : tree.Right) is not { } shrunk)
        {
            return null;
        }
        if (bug == "delete_4")
        {
            return shrunk;
        }
        if (less)
        {
            return tree.Left.Is(Colour.Black) is not null ? BalLeft(bug, shrunk, tree.Entry, tree.Right) : Red(shrunk, tree.Entry, tree.Right);
        }
        return tree.Right.Is(Colour.Black) is not null ? BalRight(bug, tree.Left, tree.Entry, shrunk) : Red(tree.Left, tree.Entry, shrunk);
    }

    /// <summary><paramref name="left"/>, one black node short, and <paramref name="right"/> under one node.</summary>
    private static Tree? BalLeft(string bug, Tree left, (int Key, int Value) x, Tree right)
    {
        if (left.Is(Colour.Red) is not null)
        {
            return Red(left.Painted(Colour.Black), x, right);
        }
        if (right.Is(Colour.Black) is not null)
        {
            return Balance(bug, left, x, right.Painted(Colour.Red));
        }
        if (right.Is(Colour.Red) is not { } z || z.Left.Is(Colour.Black) is not { } y || z.Right.Is(Colour.Black) is null)
        {
            return null;
        }
        // Painted red, z's right branch gives up the black node its left one lost.
        var last = z.Right.Painted(Miscoloured(bug, "miscolor_balLeft", Colour.Red, Colour.Black));
        var rest = Balance(bug, y.Right, z.Entry, last);
        return Red(Black(left, x, y.Left), y.Entry, rest);
    }

    /// <summary><paramref name="left"/> and <paramref name="right"/>, one black node short, under one node: <see cref="BalLeft"/>'s mirror image.</summary>
    private static Tree? BalRight(string bug, Tree left, (int Key, int Value) z, Tree right)
    {
        if (right.Is(Colour.Red) is not null)
        {
            return Red(left, z, right.Painted(Colour.Black));
        }
        if (left.Is(Colour.Black) is not null)
        {
            return Balance(bug, left.Painted(Colour.Red), z, right);
        }
        if (left.Is(Colour.Red) is not { } x || x.Right.Is(Colour.Black) is not { } y || x.Left.Is(Colour.Black) is null)
        {
            return null;
        }
        var first = x.Left.Painted(Miscoloured(bug, "miscolor_balRight", Colour.Red, Colour.Black));
        var rest = Balance(bug, first, x.Entry, y.Left);
        return Red(rest, y.Entry, Black(y.Right, z, right));
    }

    /// <summary>Two trees as deep as each other as one, every key of the first below the second's.</summary>
    private static Tree? Join(string bug, Tree left, Tree right)
    {
        if (left.IsEmpty)
        {
            return right;
        }
        if (right.IsEmpty)
        {
            return left;
        }
        var (leftRed, rightRed) = (left.Is(Colour.Red) is not null, right.Is(Colour.Red) is not null);
        if (leftRed != rightRed)
        {
            return leftRed
                ? Join(bug, left.Right, right) is { } joined ? Red(left.Left, left.Entry, joined) : null
                : Join(bug, left, right.Left) is { } inner ? Red(inner, right.Entry, right.Right) : null;
        }
        if (Join(bug, left.Right, right.Left) is not { } middle)
        {
            return null;
        }
        return leftRed ? JoinedReds(bug, left, middle, right) : JoinedBlacks(bug, left, middle, right);
    }

    private static Tree JoinedReds(string bug, Tree a, Tree middle, Tree d)
    {
        var colour = Miscoloured(bug, "miscolor_join_1", Colour.Red, Colour.Black);
        return middle.Is(Colour.Red) is { } m
            ? Red(Tree.Coloured(colour, a.Left, a.Entry, m.Left), m.Entry, Tree.Coloured(colour, m.Right, d.Entry, d.Right))
            : Red(a.Left, a.Entry, Red(middle, d.Entry, d.Right));
    }

    private static Tree? JoinedBlacks(string bug, Tree a, Tree middle, Tree d)
    {
        var colour = Miscoloured(bug, "miscolor_join_2", Colour.Black, Colour.Red);
        return middle.Is(Colour.Red) is { } m
            ? Red(Tree.Coloured(colour, a.Left, a.Entry, m.Left), m.Entry, Tree.Coloured(colour, m.Right, d.Entry, d.Right))
            : BalLeft(bug, a.Left, a.Entry, Black(middle, d.Entry, d.Right));
    }
}
