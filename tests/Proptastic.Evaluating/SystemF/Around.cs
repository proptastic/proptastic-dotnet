using System.Collections.Generic;
using System.Linq;

namespace Proptastic.Evaluating.SystemF;

/// <summary>The binders around a term, the nearest last, and the bug in moving their types.</summary>
/// <param name="Bug">The bug planted.</param>
/// <param name="Bounds">Each type variable's bound, as it was outside its binder.</param>
/// <param name="Vars">Each term variable's type, as it is here.</param>
internal sealed record Around(string Bug, IReadOnlyList<Type> Bounds, IReadOnlyList<Type> Vars)
{
    /// <summary>How many comparisons a subtyping takes before it's refused: a bug can make a variable its own bound, which never ends.</summary>
    private const int Comparisons = 1_000;

    internal static Around Nothing(string bug) => new(bug, [], []);

    internal Around WithVar(Type type) => this with { Vars = [.. Vars, type] };

    internal Around WithBound(Type bound) => this with { Bounds = [.. Bounds, bound], Vars = [.. Vars.Select(type => Reduction.TShift(Bug, 0, type))] };

    private Type? Bound(int n)
    {
        if (n < 0 || n >= Bounds.Count)
        {
            return null;
        }
        var bound = Bounds[Bounds.Count - 1 - n];
        for (var each = 0; each <= n; each++)
        {
            bound = Reduction.TShift(Bug, 0, bound);
        }
        return bound;
    }

    internal bool IsBelow(Type one, Type other)
    {
        var left = Comparisons;
        return Below(one, other, ref left);
    }

    /// <summary>
    /// Whether <paramref name="one"/> is a subtype of <paramref name="other"/>: the full rule, which
    /// lets the bounds of two <c>All</c>s differ. The printed answers are the smallest under the
    /// kernel rule too.
    /// </summary>
    private bool Below(Type one, Type other, ref int left)
    {
        if (left == 0)
        {
            return false;
        }
        left--;
        return (one, other) switch
        {
            (_, TopType) => true,
            (TVar(var n), TVar(var m)) when n == m => true,
            (TVar(var n), _) => Bound(n) is { } bound && Below(bound, other, ref left),
            _ => Structurally(one, other, ref left),
        };
    }

    /// <summary>Whether two arrows, or two <c>All</c>s, are one below the other, part by part.</summary>
    private bool Structurally(Type one, Type other, ref int left)
    {
        switch (one, other)
        {
            case (Arr(var from, var to), Arr(var otherFrom, var otherTo)):
                return Below(otherFrom, from, ref left) && Below(to, otherTo, ref left);
            case (All(var bound, var body), All(var otherBound, var otherBody)):
                return Below(otherBound, bound, ref left) && WithBound(otherBound).Below(body, otherBody, ref left);
            default:
                return false;
        }
    }

    /// <summary>The type, or the first of its bounds that isn't a variable.</summary>
    internal Type? Exposed(Type type)
    {
        Type? at = type;
        for (var steps = 0; steps < Bounds.Count + 1 && at is not null; steps++)
        {
            if (at is not TVar(var n))
            {
                return at;
            }
            at = Bound(n);
        }
        return null;
    }

    /// <summary>The least type <paramref name="term"/> has here.</summary>
    internal Type? TypeOf(Term term)
    {
        var binders = Bounds.Count;
        return term switch
        {
            Var(var n) => n >= 0 && n < Vars.Count ? Vars[Vars.Count - 1 - n] : null,
            Abs(var from, var body) when from.IsClosed(binders) => WithVar(from).TypeOf(body) is { } to ? new Arr(from, to) : null,
            TAbs(var bound, var body) when bound.IsClosed(binders) => WithBound(bound).TypeOf(body) is { } inner ? new All(bound, inner) : null,
            App(var function, var argument) => Applied(function, argument),
            TApp(var function, var type) when type.IsClosed(binders) => TypeApplied(function, type),
            _ => null,
        };
    }

    private Type? Applied(Term function, Term argument) =>
        TypeOf(function) is { } functionType && Exposed(functionType) is Arr(var takes, var gives)
            && TypeOf(argument) is { } given && IsBelow(given, takes) ? gives : null;

    private Type? TypeApplied(Term function, Type type) =>
        TypeOf(function) is { } functionType && Exposed(functionType) is All(var bound, var body)
            && IsBelow(type, bound) ? Reduction.TSubst(Bug, 0, type, body) : null;
}
