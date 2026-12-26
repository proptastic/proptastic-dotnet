using System;
using System.Collections.Generic;
using System.Linq;

namespace Proptastic.Evaluating;

/// <summary>
/// The smallest failures, by trying every input in order of size: our own check that a bug is the
/// paper's, whose answers came from a search of the same kind. Every valid tree of each size is
/// kept, as larger ones hold them.
///
/// Where the paper has no answer the smallest failures are large, so there the trees' values are
/// all 0 (<see cref="OfZeroes"/>). Those bugs only move whole entries or change colours, so a value
/// never decides whether one fails, and a failure with any other value isn't a smallest one.
/// </summary>
internal sealed class TreeSearch
{
    /// <summary>Whether every value in them is 0.</summary>
    private bool zeroes;

    private readonly Dictionary<(int Size, bool Coloured), List<Tree>> whole = [];

    private readonly Dictionary<Place, List<Tree>> parts = [];

    /// <summary>What a red-black subtree has to be: how many black nodes are on each way down, and whether its top may be red. Null for a search tree's.</summary>
    private readonly record struct Form(int Height, bool MayBeRed);

    /// <summary>Where a subtree's keys are, its size and its form.</summary>
    private readonly record struct Place(int Low, int High, int Size, Form? Form);

    /// <summary>Trees whose values are all 0.</summary>
    internal static TreeSearch OfZeroes() => new() { zeroes = true };

    /// <summary>The numbers in order of size: 0, 1, -1, 2, -2.</summary>
    internal static int Number(int rank)
    {
        var half = (rank + 1) / 2;
        return rank % 2 == 1 ? half : -half;
    }

    internal static int Rank(int number) => (int)((2 * (long)Math.Abs((long)number)) - (number > 0 ? 1 : 0));

    /// <summary>An input's size: 1 for each node, and each number's place in the order above.</summary>
    internal static int Size(TreeInput input) =>
        input.Trees.SelectMany(tree => tree.Entries()).Sum(entry => 1 + Rank(entry.Key) + Rank(entry.Value))
            + input.Ints.Sum(Rank);

    private List<Tree> Of(int size, bool coloured)
    {
        if (whole.TryGetValue((size, coloured), out var known))
        {
            return known;
        }
        // A red-black tree's top is black, and one height black nodes deep has as many nodes.
        Form?[] forms = coloured ? [.. Enumerable.Range(0, size + 1).Select(height => (Form?)new Form(height, false))] : [null];
        var all = forms.SelectMany(form => Part(new Place(-size, size, size, form))).ToList();
        whole[(size, coloured)] = all;
        return all;
    }

    private List<Tree> Part(Place asked)
    {
        var place = asked with { Low = Math.Max(asked.Low, -asked.Size), High = Math.Min(asked.High, asked.Size) };
        if (parts.TryGetValue(place, out var known))
        {
            return known;
        }
        var trees = new List<Tree>();
        if (place.Size == 0)
        {
            if (place.Form is not { } form || form.Height == 0)
            {
                trees.Add(Tree.E);
            }
        }
        else
        {
            foreach (var top in Tops(place.Form))
            {
                Topped(place, top, trees);
            }
        }
        parts[place] = trees;
        return trees;
    }

    /// <summary>The trees at <paramref name="place"/> with a top of the colour, its branches of the form.</summary>
    private void Topped(Place place, (Colour? Colour, Form? Form) top, List<Tree> trees)
    {
        for (var key = place.Low; key <= place.High; key++)
        {
            if (Rank(key) >= place.Size)
            {
                continue;
            }
            var left = place.Size - 1 - Rank(key);
            var values = zeroes ? 0 : left;
            for (var value = 0; value <= values; value++)
            {
                for (var onLeft = 0; onLeft <= left - value; onLeft++)
                {
                    var lefts = Part(new Place(place.Low, key - 1, onLeft, top.Form));
                    var rights = Part(new Place(key + 1, place.High, left - value - onLeft, top.Form));
                    var entry = (key, Number(value));
                    trees.AddRange(lefts.SelectMany(l => rights.Select(r => Tree.Coloured(top.Colour, l, entry, r))));
                }
            }
        }
    }

    /// <summary>The tops a subtree of the form may have, each with the form its branches then have.</summary>
    private static IEnumerable<(Colour? Colour, Form? Form)> Tops(Form? form)
    {
        var (height, mayBeRed) = form is { } given ? (given.Height, given.MayBeRed) : (0, false);
        if (form is null)
        {
            yield return (null, null);
        }
        if (mayBeRed)
        {
            yield return (Colour.Red, new Form(height, false));
        }
        if (height > 0)
        {
            yield return (Colour.Black, new Form(height - 1, true));
        }
    }

    /// <summary>Hands <paramref name="see"/> every valid input of the shape and <paramref name="size"/>.</summary>
    private void Each((int Trees, int Ints) shape, bool coloured, int size, Action<TreeInput> see) =>
        Filled((shape, coloured), size, ([], []), see);

    private void Filled(((int Trees, int Ints) Shape, bool Coloured) kind, int size, (List<Tree> Trees, List<int> Ints) input, Action<TreeInput> see)
    {
        var (moreTrees, moreInts) = (kind.Shape.Trees - input.Trees.Count, kind.Shape.Ints - input.Ints.Count);
        var last = moreTrees + moreInts == 1;
        for (var part = last ? size : 0; part <= size; part++)
        {
            if (moreTrees == 0)
            {
                input.Ints.Add(Number(part));
                Next(kind, size - part, input, see);
                input.Ints.RemoveAt(input.Ints.Count - 1);
                continue;
            }
            foreach (var tree in Of(part, kind.Coloured))
            {
                input.Trees.Add(tree);
                Next(kind, size - part, input, see);
                input.Trees.RemoveAt(input.Trees.Count - 1);
            }
        }
    }

    /// <summary>Hands <paramref name="see"/> the input once it holds all its shape asks, else fills in the rest, <paramref name="left"/> in size.</summary>
    private void Next(((int Trees, int Ints) Shape, bool Coloured) kind, int left, (List<Tree> Trees, List<int> Ints) input, Action<TreeInput> see)
    {
        if (input.Trees.Count == kind.Shape.Trees && input.Ints.Count == kind.Shape.Ints)
        {
            see(new TreeInput([.. input.Trees], [.. input.Ints]));
        }
        else
        {
            Filled(kind, left, input, see);
        }
    }

    /// <summary>Every failure of the smallest size up to <paramref name="most"/> that has any.</summary>
    internal List<TreeInput>? Smallest(TreeProgram program, Planted<TreeInput> task, int most)
    {
        var shape = TreeProgram.Shape(task.Property);
        for (var size = 0; size <= most; size++)
        {
            var failures = new List<TreeInput>();
            Each(shape, program.Coloured, size, input =>
            {
                if (!program.Holds(task, input))
                {
                    failures.Add(input);
                }
            });
            if (failures.Count > 0)
            {
                return failures;
            }
        }
        return null;
    }
}
