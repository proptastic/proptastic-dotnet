using System;

namespace Proptastic;

/// <summary>
/// Domains of values that hold values like themselves, each branch drawn in a span of its own, so
/// the shrinker can change the shape and keep the branches (decision 207).
/// </summary>
internal static class Recursion
{
    /// <summary>
    /// How likely a value goes on past a leaf, at each level, the top first: less the deeper it is,
    /// so a list of branches has tens of leaves, not thousands. Past the last, there are only leaves.
    /// </summary>
    private static readonly double[] GoesOn = [0.75, 0.5, 0.25, 0.125];

    /// <summary>How many branches deep a rule that never ends is stopped, with a message, rather than by the stack.</summary>
    internal const int Deepest = 100;

    /// <summary>
    /// A value from <paramref name="leaf"/>, or from the domain <paramref name="inner"/> makes of
    /// the branches it's handed: a flag raised three times in four at the top, then one in two,
    /// one in four and one in eight a level down each; the fifth level is a leaf with no flag.
    /// <paramref name="inner"/> is called once for each of the four levels, the deepest first.
    /// </summary>
    internal static Domain<T> Of<T>(Domain<T> leaf, Func<Domain<T>, Domain<T>> inner)
    {
        ArgumentNullException.ThrowIfNull(leaf);
        ArgumentNullException.ThrowIfNull(inner);
        Domain<T> level = new Branch<T>(leaf.Draw, leaf.Refusal, $"Recursive({leaf.Shape})");
        for (var at = GoesOn.Length - 1; at >= 0; at--)
        {
            var goesOn = inner(level) ?? throw new ArgumentException("proptastic: Recursive()'s inner gave null.", nameof(inner));
            var chance = GoesOn[at];
            level = new Branch<T>(
                source => source.Flag(chance) ? source.Draw(goesOn) : source.Draw(leaf),
                level.Refusal ?? goesOn.Refusal,
                $"Recursive({leaf.Shape},{goesOn.Shape})");
        }
        return level;
    }

    /// <summary>
    /// A value whose branches are each told what they may be: <paramref name="branch"/> makes the
    /// domain for what it's told, <paramref name="top"/> first, and draws each branch inside from
    /// the domain it's handed for what it tells it next. 100 branches deep it's refused.
    /// </summary>
    internal static Domain<T> From<TTold, T>(TTold top, Func<TTold, Func<TTold, Domain<T>>, Domain<T>> branch)
    {
        ArgumentNullException.ThrowIfNull(branch);
        return new Made<T>(source => source.Draw(Told(top, 0, branch)));
    }

    /// <summary>The branch told <paramref name="now"/>, <paramref name="depth"/> branches inside the top.</summary>
    private static Domain<T> Told<TTold, T>(TTold now, int depth, Func<TTold, Func<TTold, Domain<T>>, Domain<T>> branch)
    {
        if (depth == Deepest)
        {
            throw new ArgumentException(
                $"proptastic: Recursive() went {Deepest} branches deep, and was told {now} there: "
                + "draw a value with no branches once what it's told runs out.");
        }
        return new Branch<T>(source => source.Draw(branch(now, next => Told(next, depth + 1, branch))), null, "Recursive(…)");
    }
}

/// <summary>A leaf or a value of its branches, in a span of its own, so the shrinker can change the shape and keep the branches.</summary>
internal sealed class Branch<T>(Func<Source, T> body, string? refusal, string shape) : Domain<T>
{
    internal override string? Refusal => refusal;

    internal override string Shape => shape;

    public override T Draw(Source source)
    {
        var span = source.Open(Label.Branch);
        try
        {
            return body(source);
        }
        finally
        {
            source.Close(span);
        }
    }
}
