using System;
using System.Collections.Generic;
using System.Linq;

namespace Proptastic.Evaluating.SystemF;

/// <summary>Spells a well-typed draw of a term under every type it can be drawn at, as one term has several, and keeps the simplest.</summary>
internal sealed class FsubSpeller
{
    private readonly FsubSearch search = new();

    /// <summary>The simplest choices that draw <paramref name="term"/> well typed, if any do.</summary>
    internal static ulong[]? Spelled(Term term)
    {
        var around = Around.Nothing("");
        if (around.TypeOf(term) is not { } least)
        {
            return null;
        }
        var speller = new FsubSpeller();
        var wanted = speller.Types(0, least.Size).Where(type => FsubWays.HasTerm(around, type)).ToList();
        return Simplest(wanted.Select(type =>
            TypeSpelled(type, 0, FsubWays.TypeLevels) is { } start && speller.Term(term, (around, type), FsubWays.Levels) is { } rest
                ? [.. start, .. rest]
                : (ulong[]?)null));
    }

    private static ulong[]? Simplest(IEnumerable<ulong[]?> ways) =>
        ways.OfType<ulong[]>().Aggregate((ulong[]?)null, (least, way) => least is null || Shorter(way, least) ? way : least);

    private static bool Shorter(ulong[] one, ulong[] other) =>
        one.Length != other.Length ? one.Length < other.Length : one.Zip(other).FirstOrDefault(pair => pair.First != pair.Second) is var (a, b) && a < b;

    /// <summary>Every type up to <paramref name="size"/>.</summary>
    private List<Type> Types(int binders, int size) => [.. Enumerable.Range(0, size + 1).SelectMany(each => search.Types(binders, each))];

    /// <summary>The choice that picks <paramref name="one"/> of <paramref name="options"/>, or null where it isn't among them.</summary>
    private static ulong[]? Picked<T>(List<T> options, T one)
    {
        var at = options.IndexOf(one);
        return at < 0 ? null : options.Count == 1 ? [] : [(ulong)at];
    }

    /// <summary>The choices that draw <paramref name="type"/>, or null where it has more levels than are drawn.</summary>
    internal static ulong[]? TypeSpelled(Type type, int binders, int levels)
    {
        if (Picked(FsubWays.TypeTops(binders, levels), TopOf(type)) is not { } start)
        {
            return null;
        }
        var (one, other, within) = type switch
        {
            Arr(var from, var to) => (from, to, binders),
            All(var bound, var body) => (bound, body, binders + 1),
            _ => (null!, null!, 0),
        };
        if (one is null)
        {
            return start;
        }
        return TypeSpelled(one, binders, levels - 1) is { } first && TypeSpelled(other, within, levels - 1) is { } second
            ? [.. start, .. first, .. second]
            : null;
    }

    /// <summary>What <paramref name="type"/> is at its top: a variable, with its index, an arrow, a bound or top.</summary>
    private static FsubWays.TypeTop TopOf(Type type) => type switch
    {
        TVar(var n) => new FsubWays.TypeTop("var", n),
        Arr => new FsubWays.TypeTop("arr"),
        All => new FsubWays.TypeTop("all"),
        _ => new FsubWays.TypeTop("top"),
    };

    /// <summary>
    /// The simplest choices that draw a function and its argument, and the type asked of the
    /// argument before them, which is any between its own and the one the function takes.
    /// </summary>
    private ulong[]? Applied((Term Function, Term Argument) app, (Around Around, Type Type) asked, int levels)
    {
        var (around, type) = asked;
        if (around.TypeOf(app.Function) is not { } functionType || around.Exposed(functionType) is not Arr(var from, _))
        {
            return null;
        }
        var binders = around.Bounds.Count;
        var froms = Types(binders, from.Size).Where(each => FsubWays.HasTerm(around, each));
        return Simplest(froms.Select(each =>
            TypeSpelled(each, binders, FsubWays.TypeLevels) is { } start
                && Term(app.Function, (around, new Arr(each, type)), levels) is { } function
                && Term(app.Argument, (around, each), levels) is { } argument
                ? [.. start, .. function, .. argument]
                : (ulong[]?)null));
    }

    private static FsubWays.Top TopOf(Term term) => term switch
    {
        Var(var n) => new FsubWays.Top("var", n),
        Abs => FsubWays.AbsTop,
        TAbs => FsubWays.TAbsTop,
        App => FsubWays.AppTop,
        _ => FsubWays.TAppTop,
    };

    /// <summary>The simplest choices that draw <paramref name="term"/> where a type below the one asked is asked for.</summary>
    private ulong[]? Term(Term term, (Around Around, Type Type) asked, int levels)
    {
        var (around, type) = asked;
        if (around.TypeOf(term) is not { } least || !around.IsBelow(least, type))
        {
            return null;
        }
        if (Picked(FsubWays.Tops(around, type, levels), TopOf(term)) is not { } start)
        {
            return null;
        }
        return Rest(term, asked, levels) is { } rest ? [.. start, .. rest] : null;
    }

    private ulong[]? Rest(Term term, (Around Around, Type Type) asked, int levels)
    {
        var (around, type) = asked;
        var below = Math.Max(levels - 1, 0);
        return (term, type) switch
        {
            (Var, _) => [],
            (Abs(var from, var body), Arr(var takes, var to)) => from == takes ? Term(body, (around.WithVar(from), to), levels) : null,
            (TAbs(var bound, var body), All(var asks, var to)) => bound == asks ? Term(body, (around.WithBound(bound), to), levels) : null,
            (App(var function, var argument), _) => Applied((function, argument), asked, below),
            (TApp(var function, var argument), _) => TypeApplied((function, argument), asked, below),
            _ => Abstracted(term, around, below),
        };
    }

    /// <summary>The choices that draw an abstraction where any term will do: what it binds, then its body.</summary>
    private ulong[]? Abstracted(Term term, Around around, int below)
    {
        var binders = around.Bounds.Count;
        return term switch
        {
            Abs(var from, var body) => Then(TypeSpelled(from, binders, FsubWays.TypeLevels), Term(body, (around.WithVar(from), Type.Top), below)),
            TAbs(var bound, var body) => Then(TypeSpelled(bound, binders, FsubWays.TypeLevels), Term(body, (around.WithBound(bound), Type.Top), below)),
            _ => null,
        };
    }

    private ulong[]? TypeApplied((Term Function, Type Argument) app, (Around Around, Type Type) asked, int below)
    {
        var (around, type) = asked;
        if (TypeSpelled(app.Argument, around.Bounds.Count, FsubWays.TypeLevels) is not { } start)
        {
            return null;
        }
        var each = FsubWays.Functions(around, app.Argument, type);
        return Simplest(each.Select(whole =>
            Term(app.Function, (around, whole), below) is { } function && Picked(each, whole) is { } picked
                ? [.. start, .. picked, .. function]
                : (ulong[]?)null));
    }

    private static ulong[]? Then(ulong[]? first, ulong[]? second) => first is null || second is null ? null : [.. first, .. second];
}
