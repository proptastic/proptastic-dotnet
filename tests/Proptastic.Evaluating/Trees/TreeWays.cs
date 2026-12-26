using System;
using System.Collections.Generic;
using System.Linq;
using static Proptastic.Properties;

namespace Proptastic.Evaluating;

/// <summary>How a property's trees are drawn.</summary>
internal enum TreeWay
{
    /// <summary>Any tree, by its type: the property's precondition rejects one that isn't valid.</summary>
    Any,

    /// <summary>Valid trees only, each key within the ones above it.</summary>
    Valid,

    /// <summary>Whatever a list of inserts makes of an empty tree.</summary>
    Built,
}

/// <summary>
/// The trees drawn three ways, each as a person would write it with proptastic's own domains, and
/// the choices that draw a given tree. The ways are each language's; the spellings are shared, as
/// one way draws the same from the same choices in every language.
/// </summary>
internal sealed class TreeWays(TreeProgram program, Func<TreeProgram, TreeWay, Domain<Tree>> trees) : IWays<TreeInput, TreeWay>
{
    internal TreeProgram Program { get; } = program;

    /// <summary>How many levels a valid search tree is drawn down to.</summary>
    internal const int Levels = 5;

    /// <summary>How likely a valid search tree goes on at each branch: some 8 nodes in all.</summary>
    internal const double Grows = 0.7;

    /// <summary>The most black nodes on a way down a valid red-black tree.</summary>
    internal const uint Tallest = 3;

    /// <summary>The least and the most a key may be: the first past the second where none is left.</summary>
    internal static readonly (long Low, long High) All = (int.MinValue, int.MaxValue);

    /// <summary>The trees, drawn by <paramref name="way"/>.</summary>
    internal Domain<Tree> Trees(TreeWay way) => trees(Program, way);

    internal static Integers<int> Key((long Low, long High) room) => Integers().AtLeast((int)room.Low).AtMost((int)room.High);

    /// <summary>The room for the key over two branches with <paramref name="height"/> black nodes on each way down, which hold at least 2^height - 1 keys each.</summary>
    internal static (long Low, long High) Middle((long Low, long High) room, int height)
    {
        var least = (1L << height) - 1;
        return (room.Low + least, room.High - least);
    }

    /// <summary>A top's colour, and what its branches are to be.</summary>
    internal static (Colour Colour, (int Height, bool MayBeRed) Below) Below(bool isRed, int height) =>
        isRed ? (Colour.Red, (height, false)) : (Colour.Black, (height - 1, true));

    public Domain<TreeInput> Inputs(TreeWay way, Planted<TreeInput> task) => Inputs(way, TreeProgram.Shape(task.Property));

    /// <summary>What a property of the shape is given, its trees drawn by <paramref name="way"/>: several draws, as its own arguments would be.</summary>
    internal Domain<TreeInput> Inputs(TreeWay way, (int Trees, int Ints) shape)
    {
        var tree = Trees(way);
        var number = Integers();
        return shape switch
        {
            (1, 0) => tree.Map(t => new TreeInput([t], [])),
            (1, 1) => Domain(tree, number, (t, a) => new TreeInput([t], [a])),
            (1, 2) => Domain(tree, number, number, (t, a, b) => new TreeInput([t], [a, b])),
            (1, 3) => Domain(tree, number, number, number, (t, a, b, c) => new TreeInput([t], [a, b, c])),
            (1, 4) => Domain(tree, number, number, number, number, (t, a, b, c, d) => new TreeInput([t], [a, b, c, d])),
            (2, 0) => Domain(tree, tree, (t, u) => new TreeInput([t, u], [])),
            (2, 1) => Domain(tree, tree, number, (t, u, a) => new TreeInput([t, u], [a])),
            (2, 2) => Domain(tree, tree, number, number, (t, u, a, b) => new TreeInput([t, u], [a, b])),
            (3, 0) => Domain(tree, tree, tree, (t, u, w) => new TreeInput([t, u, w], [])),
            _ => throw new ArgumentException($"no property is given {shape}"),
        };
    }

    /// <summary>Every run of choices that might draw <paramref name="input"/>, its trees by <paramref name="way"/>.</summary>
    public IEnumerable<ulong[]> Spellings(TreeWay way, Planted<TreeInput> task, TreeInput input)
    {
        IEnumerable<ulong[]> spelled = [[]];
        foreach (var tree in input.Trees)
        {
            var ways = Spellings(way, tree);
            spelled = spelled.SelectMany(start => ways.Select(more => (ulong[])[.. start, .. more])).ToList();
        }
        ulong[] ints = [.. input.Ints.Select(Spelled)];
        return spelled.Select(start => (ulong[])[.. start, .. ints]);
    }

    /// <summary>The choice the plain integers draw <paramref name="number"/> from.</summary>
    internal static ulong Spelled(int number) => Spelled(Integers(), number);

    internal static ulong Spelled(Integers<int> domain, int number) => domain.PlainChoices(number)![0];

    /// <summary>Every run of choices <paramref name="way"/> might draw <paramref name="tree"/> from.</summary>
    private List<List<ulong>> Spellings(TreeWay way, Tree tree) => way switch
    {
        TreeWay.Any => [AnySpelled(tree)],
        TreeWay.Valid when Program.Coloured => [[(ulong)Rbt.Height(tree)!.Value, .. ValidRbtSpelled(tree, All, (Rbt.Height(tree)!.Value, false))]],
        TreeWay.Valid => [ValidBstSpelled(tree, All)],
        _ => [.. Orders(tree.Entries()).Where(order => Program.Built(order).Equals(tree)).Select(BuiltSpelled)],
    };

    private static List<ulong> AnySpelled(Tree tree)
    {
        if (tree.IsEmpty)
        {
            return [0];
        }
        List<ulong> start = tree.Colour is { } colour ? [1, colour == Colour.Black ? 1UL : 0UL] : [1];
        return [.. start, .. AnySpelled(tree.Left), Spelled(tree.Key), Spelled(tree.Value), .. AnySpelled(tree.Right)];
    }

    private static List<ulong> ValidBstSpelled(Tree tree, (long Low, long High) room)
    {
        if (tree.IsEmpty)
        {
            // No room, no choice.
            return room.Low > room.High ? [] : [0];
        }
        var at = (long)tree.Key;
        return
        [
            1, Spelled(Key(room), tree.Key), Spelled(tree.Value),
            .. ValidBstSpelled(tree.Left, (room.Low, at - 1)),
            .. ValidBstSpelled(tree.Right, (at + 1, room.High)),
        ];
    }

    private static List<ulong> ValidRbtSpelled(Tree tree, (long Low, long High) room, (int Height, bool MayBeRed) form)
    {
        var isRed = !tree.IsEmpty && tree.Colour == Colour.Red;
        var over = Middle(room, form.Height);
        List<ulong> spelled = form.MayBeRed && over.Low <= over.High ? [isRed ? 1UL : 0UL] : [];
        if (!tree.IsEmpty)
        {
            var (_, below) = Below(isRed, form.Height);
            spelled.Add(Spelled(Key(Middle(room, below.Height)), tree.Key));
            spelled.Add(Spelled(tree.Value));
            var at = (long)tree.Key;
            spelled.AddRange(ValidRbtSpelled(tree.Left, (room.Low, at - 1), below));
            spelled.AddRange(ValidRbtSpelled(tree.Right, (at + 1, room.High), below));
        }
        return spelled;
    }

    private static List<ulong> BuiltSpelled(List<(int Key, int Value)> entries) =>
        [.. entries.SelectMany(entry => (ulong[])[1, Spelled(entry.Key), Spelled(entry.Value)]), 0];

    /// <summary>Every order of <paramref name="entries"/>.</summary>
    private static List<List<(int Key, int Value)>> Orders(List<(int Key, int Value)> entries)
    {
        if (entries.Count == 0)
        {
            return [[]];
        }
        return
        [
            .. Enumerable.Range(0, entries.Count).SelectMany(first =>
            {
                var rest = entries.Where((_, at) => at != first).ToList();
                return Orders(rest).Select(order => (List<(int Key, int Value)>)[entries[first], .. order]);
            }),
        ];
    }
}

/// <summary>The trees drawn in C#: by type with <c>Any</c>, whole with <c>Recursive</c>, and built from a list.</summary>
internal static class CSharpTreeWays
{
    /// <summary>The program's trees, drawn in C#.</summary>
    internal static TreeWays For(TreeProgram program) => new(program, Trees);

    /// <summary>A search tree's type as a person has it, whose <c>Any</c> draws its trees.</summary>
    internal abstract record AnyBst
    {
        internal abstract Tree Tree();
    }

    internal sealed record EmptyBst : AnyBst
    {
        internal override Tree Tree() => Evaluating.Tree.E;
    }

    internal sealed record NodeBst(AnyBst Left, int Key, int Value, AnyBst Right) : AnyBst
    {
        internal override Tree Tree() => Evaluating.Tree.Node(Left.Tree(), (Key, Value), Right.Tree());
    }

    /// <summary>A red-black tree's type as a person has it.</summary>
    internal abstract record AnyRbt
    {
        internal abstract Tree Tree();
    }

    internal sealed record EmptyRbt : AnyRbt
    {
        internal override Tree Tree() => Evaluating.Tree.E;
    }

    internal sealed record NodeRbt(Colour Colour, AnyRbt Left, int Key, int Value, AnyRbt Right) : AnyRbt
    {
        internal override Tree Tree() => Evaluating.Tree.Coloured(Colour, Left.Tree(), (Key, Value), Right.Tree());
    }

    private static Domain<Tree> Trees(TreeProgram program, TreeWay way) => way switch
    {
        TreeWay.Any when program.Coloured => Any<AnyRbt>().Map(tree => tree.Tree()),
        TreeWay.Any => Any<AnyBst>().Map(tree => tree.Tree()),
        TreeWay.Valid when program.Coloured => Domain(source => source.Draw(ValidRbt((int)source.Draw(Integers<uint>().AtMost(TreeWays.Tallest))))),
        TreeWay.Valid => ValidBst(),
        _ => Lists(Domain(Integers(), Integers(), (key, value) => (key, value))).Map(program.Built),
    };

    /// <summary>A search tree, each branch told the room for its keys and how many levels are left.</summary>
    private static Domain<Tree> ValidBst() =>
        Recursive<((long Low, long High) Room, int Levels), Tree>((TreeWays.All, TreeWays.Levels), (told, inner) => Domain(source =>
        {
            var ((low, high), levels) = told;
            if (low > high || levels == 0 || !source.Flag(TreeWays.Grows))
            {
                return Tree.E;
            }
            var entry = (source.Draw(TreeWays.Key((low, high))), source.Draw(Integers()));
            var at = (long)entry.Item1;
            var left = source.Draw(inner(((low, at - 1), levels - 1)));
            return Tree.Node(left, entry, source.Draw(inner(((at + 1, high), levels - 1))));
        }));

    /// <summary>
    /// A red-black tree with <paramref name="height"/> black nodes on each way down, each branch
    /// told the room for its keys, its own height and whether its top may be red, which it is only
    /// where a red one fits.
    /// </summary>
    private static Domain<Tree> ValidRbt(int height) =>
        Recursive<((long Low, long High) Room, (int Height, bool MayBeRed) Form), Tree>((TreeWays.All, (height, false)), (told, inner) => Domain(source =>
        {
            var (room, (tall, mayBeRed)) = told;
            var over = TreeWays.Middle(room, tall);
            var isRed = mayBeRed && over.Low <= over.High && source.Flag(0.5);
            if (!isRed && tall == 0)
            {
                return Tree.E;
            }
            var (colour, below) = TreeWays.Below(isRed, tall);
            var entry = (source.Draw(TreeWays.Key(TreeWays.Middle(room, below.Height))), source.Draw(Integers()));
            var at = (long)entry.Item1;
            var left = source.Draw(inner(((room.Low, at - 1), below)));
            var right = source.Draw(inner(((at + 1, room.High), below)));
            return Tree.Coloured(colour, left, entry, right);
        }));
}
