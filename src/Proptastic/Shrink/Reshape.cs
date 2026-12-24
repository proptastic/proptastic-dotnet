using System;
using System.Collections.Generic;
using System.Linq;

namespace Proptastic;

/// <summary>
/// A recursive value's shape changed and its branches kept, tried once nothing else makes
/// progress (decision 207): a balanced tree one level lower, say, takes other branches to stay
/// balanced, and every choice after the height belongs to another draw. So each candidate is
/// replayed by <see cref="Branches"/>.
/// </summary>
internal sealed partial class Shrinker
{
    /// <summary>The most candidates a change of shape looks at before it gives up, as a large tree has very many.</summary>
    internal const int MostReshaped = 1_500;

    /// <summary>How many times the budget a recursive value's shrink takes, as its shape has many changes to try.</summary>
    internal const int Branching = 2;

    /// <summary>One past the highest value a later number is set to, along with a change of shape.</summary>
    private const ulong SmallValues = 7;

    /// <summary>
    /// The first simpler failure from <paramref name="start"/>, which fails, that a change of shape
    /// gives, or <paramref name="start"/>, within <paramref name="budget"/> runs of
    /// <paramref name="branched"/>, which runs a tree.
    /// </summary>
    internal static Shrunk Reshaped(Typed start, Func<Branches, Ran> branched, int budget)
    {
        var reshape = new Shrinker(start, budget, _ => Ran.Passing(), nested: true);
        if (Branches.Of(start) is { } tree)
        {
            var tried = new HashSet<Branches>();
            foreach (var candidate in Candidates(tree).Take(MostReshaped))
            {
                if (reshape.Spent || (tried.Add(candidate) && reshape.AttemptTree(candidate, branched)))
                {
                    break;
                }
            }
        }
        return new Shrunk(reshape.Current, reshape.Steps, reshape.Runs);
    }

    /// <summary>Whether the tree <paramref name="candidate"/> fails, simpler than the best so far: then what it drew is the best.</summary>
    private bool AttemptTree(Branches candidate, Func<Branches, Ran> branched)
    {
        Runs++;
        var ran = branched(candidate);
        if (!ran.Failed || ran.Drawn is not { } drawn || !Simplicity.Simpler(drawn, Current))
        {
            return false;
        }
        Current = drawn;
        Steps++;
        return true;
    }

    /// <summary>
    /// Each shape alone, then with one number outside the tree set to a small value, as the key a
    /// failure deletes has to be one the new tree has.
    /// </summary>
    private static IEnumerable<Branches> Candidates(Branches start)
    {
        var with =
            from value in Enumerable.Range(0, (int)SmallValues)
            from shape in Shapes(start)
            from at in shape.Numbers(Branches.Top)
            where at > 0
            select shape.With(Branches.Top, at, (ulong)value);
        return Shapes(start).Concat(with);
    }

    /// <summary>Each number outside the tree one lower, as its height is, then none; each with each change.</summary>
    private static IEnumerable<Branches> Shapes(Branches start)
    {
        var own = start.Parts[Branches.Top].Own;
        var lowered = start.Numbers(Branches.Top)
            .Where(at => own[at].Value != 0)
            .Select(at => start.With(Branches.Top, at, own[at].Value - 1));
        return lowered.Append(start).SelectMany(Changed);
    }

    /// <summary>The shape as it is, then each branch's flag turned, each branch replaced by one inside it, and each branch's number lowered.</summary>
    private static IEnumerable<Branches> Changed(Branches shape)
    {
        var branches = Enumerable.Range(1, shape.Parts.Count - 1);
        return new[] { shape }
            .Concat(branches.SelectMany(branch => Turned(shape, branch)))
            .Concat(branches.SelectMany(outer => shape.Inside(outer).Select(inner => shape.Replaced(outer, inner))))
            .Concat(branches.SelectMany(branch => LoweredFirst(shape, branch)));
    }

    /// <summary>
    /// The shape with the first number of <paramref name="branch"/> one lower: a key the failure
    /// looks for and the branch that has it go down together, each lowered alone passing.
    /// </summary>
    private static IEnumerable<Branches> LoweredFirst(Branches shape, int branch)
    {
        var own = shape.Parts[branch].Own;
        return shape.Numbers(branch).Take(1)
            .Where(at => own[at].Value != 0)
            .Select(at => shape.With(branch, at, own[at].Value - 1));
    }

    /// <summary>
    /// The shape with the first flag of <paramref name="branch"/> turned: raised, it's tried again
    /// with the first number of the branch around it one higher, which makes room for what the
    /// flag adds.
    /// </summary>
    private static IEnumerable<Branches> Turned(Branches shape, int branch)
    {
        var own = shape.Parts[branch].Own;
        foreach (var at in Enumerable.Range(0, own.Length).Where(at => shape.Flag(branch, at)).Take(1))
        {
            var turned = shape.With(branch, at, 1 - own[at].Value);
            yield return turned;
            var outer = shape.Outer(branch);
            if (own[at].Value == 0 && outer != Branches.Top)
            {
                foreach (var number in shape.Numbers(outer).Take(1))
                {
                    yield return turned.With(outer, number, shape.Parts[outer].Own[number].Value + 1);
                }
            }
        }
    }
}
