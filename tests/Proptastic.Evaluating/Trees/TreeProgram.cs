using System;
using System.Collections.Generic;
using System.Linq;

namespace Proptastic.Evaluating;

/// <summary>
/// A program under test: its tasks, its operations with a bug planted, null where the bug leaves
/// a tree an operation has no case for, which fails, and whether its trees are coloured.
/// </summary>
internal sealed class TreeProgram : IBenchmark<TreeInput, TreeSearch>
{
    internal static readonly TreeProgram Bst = new("bst", "bst.txt", null, coloured: false)
    {
        insert = (bug, entry, tree) => Evaluating.Bst.Insert(bug, entry, tree),
        delete = (bug, key, tree) => Evaluating.Bst.Delete(bug, key, tree),
        union = Evaluating.Bst.Union,
        valid = tree => tree.InOrder(),
    };

    internal static readonly TreeProgram Rbt = new("rbt", "rbt.txt", "rbt-ours.txt", coloured: true)
    {
        insert = (bug, entry, tree) => Evaluating.Rbt.Insert(bug, entry, tree),
        delete = Evaluating.Rbt.Delete,
        union = (_, _, _) => throw new InvalidOperationException("no red-black task joins two trees"),
        valid = Evaluating.Rbt.Balanced,
    };

    private readonly string tasks;

    /// <summary>The smallest failures of the tasks the paper prints none for, every one of the smallest size, one a line, as <see cref="TreeSearch"/> found them.</summary>
    private readonly string? ours;

    private Func<string, (int Key, int Value), Tree, Tree?> insert = null!;

    private Func<string, int, Tree, Tree?> delete = null!;

    private Func<string, Tree, Tree, Tree> union = null!;

    private Func<Tree, bool> valid = null!;

    private TreeProgram(string name, string tasks, string? ours, bool coloured)
    {
        Name = name;
        this.tasks = tasks;
        this.ours = ours;
        Coloured = coloured;
    }

    public string Name { get; }

    public int Everyday => 4;

    /// <summary>Whether its trees are red-black ones, their nodes coloured.</summary>
    internal bool Coloured { get; }

    public IReadOnlyList<Planted<TreeInput>> Tasks() => Answers.Tasks(tasks, TreeInput.Read);

    public bool Valid(Planted<TreeInput> task, TreeInput input) => input.Trees.All(valid);

    internal bool IsValid(Tree tree) => valid(tree);

    /// <summary>The entries put into an empty tree one by one, by the insert with no bug.</summary>
    internal Tree Built(IEnumerable<(int Key, int Value)> entries) =>
        entries.Aggregate(Tree.E, (tree, entry) => insert("", entry, tree)!);

    public bool Holds(Planted<TreeInput> task, TreeInput input) => Judged(task, input) ?? false;

    public int Size(TreeInput input) => TreeSearch.Size(input);

    public TreeSearch Known() => new();

    public List<TreeInput>? Smallest(Planted<TreeInput> task, int most, TreeSearch known) => known.Smallest(this, task, most);

    public IReadOnlyList<TreeInput> Ours(Planted<TreeInput> task) => ours is null ? [] : Answers.For(ours, task, TreeInput.Read);

    /// <summary>Whether the property holds; null where an operation had no case for a tree.</summary>
    private bool? Judged(Planted<TreeInput> task, TreeInput input)
    {
        var operations = new Operations(this, task.Bug);
        if (!ByProperty.TryGetValue(task.Property, out var property))
        {
            throw new ArgumentException($"no property is {task.Property}");
        }
        return property(operations, input.Trees, input.Ints);
    }

    /// <summary>A program's operations with a bug planted.</summary>
    private sealed class Operations(TreeProgram program, string bug)
    {
        internal Tree? Insert(int key, int value, Tree? tree) => tree is null ? null : program.insert(bug, (key, value), tree);

        internal Tree? Delete(int key, Tree? tree) => tree is null ? null : program.delete(bug, key, tree);

        internal Tree Union(Tree one, Tree other) => program.union(bug, one, other);

        internal bool? Valid(Tree? tree) => tree is null ? null : program.valid(tree);

        internal static bool? Alike(Tree? one, Tree? other) =>
            one is null || other is null ? null : one.Entries().SequenceEqual(other.Entries());
    }

    /// <summary>Each property of "How to Specify It!", given its trees and numbers.</summary>
    private static readonly Dictionary<string, Func<Operations, IReadOnlyList<Tree>, IReadOnlyList<int>, bool?>> ByProperty = new()
    {
        ["InsertValid"] = (with, t, n) => with.Valid(with.Insert(n[0], n[1], t[0])),
        ["DeleteValid"] = (with, t, n) => with.Valid(with.Delete(n[0], t[0])),
        ["UnionValid"] = (with, t, _) => with.Valid(with.Union(t[0], t[1])),
        ["InsertPost"] = InsertPost,
        ["DeletePost"] = DeletePost,
        ["UnionPost"] = (with, t, n) => with.Union(t[0], t[1]).Get(n[0]) == (t[0].Get(n[0]) ?? t[1].Get(n[0])),
        ["InsertModel"] = (with, t, n) => with.Insert(n[0], n[1], t[0]) is { } after ? after.Entries().SequenceEqual(WithEntry(t[0], n[0], n[1])) : null,
        ["DeleteModel"] = (with, t, n) => with.Delete(n[0], t[0]) is { } after ? after.Entries().SequenceEqual(WithEntry(t[0], n[0], null)) : null,
        ["UnionModel"] = (with, t, _) => with.Union(t[0], t[1]).Entries().SequenceEqual(Merged(t[0], t[1])),
        ["InsertInsert"] = InsertInsert,
        ["InsertDelete"] = InsertDelete,
        ["InsertUnion"] = (with, t, n) => Operations.Alike(with.Insert(n[0], n[1], with.Union(t[0], t[1])), with.Insert(n[0], n[1], t[0]) is { } inserted ? with.Union(inserted, t[1]) : null),
        ["DeleteInsert"] = DeleteInsert,
        ["DeleteDelete"] = (with, t, n) => Operations.Alike(with.Delete(n[0], with.Delete(n[1], t[0])), with.Delete(n[1], with.Delete(n[0], t[0]))),
        ["DeleteUnion"] = DeleteUnion,
        ["UnionDeleteInsert"] = UnionDeleteInsert,
        ["UnionUnionIdem"] = (with, t, _) => Operations.Alike(with.Union(t[0], t[0]), t[0]),
        // The one property that asks for the same shape too.
        ["UnionUnionAssoc"] = (with, t, _) => with.Union(with.Union(t[0], t[1]), t[2]).Equals(with.Union(t[0], with.Union(t[1], t[2]))),
    };

    private static bool? InsertPost(Operations with, IReadOnlyList<Tree> t, IReadOnlyList<int> n)
    {
        var (k, other, v) = (n[0], n[1], n[2]);
        var kept = k == other ? v : t[0].Get(other);
        return with.Insert(k, v, t[0]) is { } after ? after.Get(other) == kept : null;
    }

    private static bool? DeletePost(Operations with, IReadOnlyList<Tree> t, IReadOnlyList<int> n)
    {
        var (k, other) = (n[0], n[1]);
        var kept = k != other ? t[0].Get(other) : null;
        return with.Delete(k, t[0]) is { } after ? after.Get(other) == kept : null;
    }

    private static bool? InsertInsert(Operations with, IReadOnlyList<Tree> t, IReadOnlyList<int> n)
    {
        var (k, l, v, w) = (n[0], n[1], n[2], n[3]);
        var once = with.Insert(k, v, t[0]);
        var expected = k == l ? once : with.Insert(l, w, once);
        return Operations.Alike(with.Insert(k, v, with.Insert(l, w, t[0])), expected);
    }

    private static bool? InsertDelete(Operations with, IReadOnlyList<Tree> t, IReadOnlyList<int> n)
    {
        var (k, l, v) = (n[0], n[1], n[2]);
        var once = with.Insert(k, v, t[0]);
        var expected = k == l ? once : with.Delete(l, once);
        return Operations.Alike(with.Insert(k, v, with.Delete(l, t[0])), expected);
    }

    private static bool? DeleteInsert(Operations with, IReadOnlyList<Tree> t, IReadOnlyList<int> n)
    {
        var (k, l, v) = (n[0], n[1], n[2]);
        var once = with.Delete(k, t[0]);
        var expected = k == l ? once : with.Insert(l, v, once);
        return Operations.Alike(with.Delete(k, with.Insert(l, v, t[0])), expected);
    }

    private static bool? DeleteUnion(Operations with, IReadOnlyList<Tree> t, IReadOnlyList<int> n)
    {
        var k = n[0];
        var (fromOne, fromOther) = (with.Delete(k, t[0]), with.Delete(k, t[1]));
        var expected = fromOne is null || fromOther is null ? null : with.Union(fromOne, fromOther);
        return Operations.Alike(with.Delete(k, with.Union(t[0], t[1])), expected);
    }

    private static bool? UnionDeleteInsert(Operations with, IReadOnlyList<Tree> t, IReadOnlyList<int> n)
    {
        var (k, v) = (n[0], n[1]);
        var (deleted, inserted) = (with.Delete(k, t[0]), with.Insert(k, v, t[1]));
        var united = deleted is null || inserted is null ? null : with.Union(deleted, inserted);
        return Operations.Alike(united, with.Insert(k, v, with.Union(t[0], t[1])));
    }

    /// <summary>The tree's entries, the key's taken out, then put in with the value, if any.</summary>
    private static List<(int Key, int Value)> WithEntry(Tree tree, int key, int? value)
    {
        var entries = tree.Entries().Where(entry => entry.Key != key).ToList();
        if (value is { } given)
        {
            entries.Add((key, given));
        }
        entries.Sort();
        return entries;
    }

    /// <summary>Both trees' entries in order, the first's where both have a key.</summary>
    private static List<(int Key, int Value)> Merged(Tree one, Tree other)
    {
        var entries = one.Entries();
        entries.AddRange(other.Entries().Where(entry => one.Get(entry.Key) is null));
        entries.Sort();
        return entries;
    }

    /// <summary>How many trees and numbers the property is given.</summary>
    internal static (int Trees, int Ints) Shape(string property) => property switch
    {
        "UnionUnionIdem" => (1, 0),
        "UnionValid" or "UnionModel" => (2, 0),
        "UnionUnionAssoc" => (3, 0),
        "DeleteValid" or "DeleteModel" => (1, 1),
        "UnionPost" or "DeleteUnion" => (2, 1),
        "InsertUnion" or "UnionDeleteInsert" => (2, 2),
        "InsertValid" or "InsertModel" or "DeletePost" or "DeleteDelete" => (1, 2),
        "InsertInsert" => (1, 4),
        _ => (1, 3),
    };
}
