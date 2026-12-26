using System;
using System.Collections.Generic;
using System.Linq;
using static Proptastic.Properties;

namespace Proptastic.Evaluating.Lambda;

/// <summary>
/// Lambda terms drawn two ways, as a person would write them, and the choices that draw a given
/// one: there's one run of them at most. The ways are each language's; the spellings are shared.
/// </summary>
internal sealed class TermWays(Func<TermWay, Domain<Term>> terms) : IWays<Term, TermWay>
{
    /// <summary>How many levels of functions a drawn type has at most, and how likely each goes on.</summary>
    internal const int TypeLevels = 3;

    internal const double TypeGrows = 0.4;

    /// <summary>How many applications inside one another a drawn term has at most.</summary>
    internal const int Levels = 4;

    internal Domain<Term> Terms(TermWay way) => terms(way);

    public Domain<Term> Inputs(TermWay way, Planted<Term> task) => Terms(way);

    /// <summary>What a term's top may be: a variable, a boolean, an abstraction or an application.</summary>
    internal sealed record Top(string Kind, int N = 0, bool B = false);

    internal static readonly Top AbsTop = new("abs");

    internal static readonly Top AppTop = new("app");

    /// <summary>The tops a term of type <paramref name="type"/> may have where <paramref name="around"/> are the binders' types, the simplest first.</summary>
    internal static List<Top> Tops(IReadOnlyList<Type> around, Type type, int levels)
    {
        var tops = Enumerable.Range(0, around.Count).Where(n => around[around.Count - 1 - n] == type).Select(n => new Top("var", n)).ToList();
        tops.AddRange(type is FunType ? [AbsTop] : [new Top("bool", 0, false), new Top("bool", 0, true)]);
        if (levels > 0)
        {
            tops.Add(AppTop);
        }
        return tops;
    }

    public IEnumerable<ulong[]> Spellings(TermWay way, Planted<Term> task, Term input)
    {
        var spelled = new List<ulong>();
        if (way == TermWay.Any)
        {
            AnySpelled(input, spelled);
            return [[.. spelled]];
        }
        var type = input.TypeIn([]);
        return type is not null && TypeSpelled(type, TypeLevels, spelled) && ValidSpelled(input, ([], type, Levels), spelled) ? [[.. spelled]] : [];
    }

    private static void AnySpelled(Term term, List<ulong> spelled)
    {
        switch (term)
        {
            case Var(var n):
                spelled.AddRange([0, (ulong)Math.Abs((long)n)]);
                break;
            case BoolTerm(var b):
                spelled.AddRange([1, b ? 1UL : 0UL]);
                break;
            case Abs(var from, var body):
                spelled.Add(2);
                AnyTypeSpelled(from, spelled);
                AnySpelled(body, spelled);
                break;
            case App(var function, var argument):
                spelled.Add(3);
                AnySpelled(function, spelled);
                AnySpelled(argument, spelled);
                break;
        }
    }

    private static void AnyTypeSpelled(Type type, List<ulong> spelled)
    {
        if (type is FunType(var from, var to))
        {
            spelled.Add(1);
            AnyTypeSpelled(from, spelled);
            AnyTypeSpelled(to, spelled);
            return;
        }
        spelled.Add(0);
    }

    /// <summary>Spells <paramref name="type"/>; false where it has more levels than are drawn.</summary>
    internal static bool TypeSpelled(Type type, int levels, List<ulong> spelled)
    {
        if (type is not FunType(var from, var to))
        {
            // At the last level there's no choice.
            if (levels > 0)
            {
                spelled.Add(0);
            }
            return true;
        }
        if (levels == 0)
        {
            return false;
        }
        spelled.Add(1);
        return TypeSpelled(from, levels - 1, spelled) && TypeSpelled(to, levels - 1, spelled);
    }

    private static Top TopOf(Term term) => term switch
    {
        Var(var n) => new Top("var", n),
        BoolTerm(var b) => new Top("bool", 0, b),
        Abs => AbsTop,
        _ => AppTop,
    };

    /// <summary>Spells <paramref name="term"/>, whose type is the one told; false where it has more levels than are drawn.</summary>
    private static bool ValidSpelled(Term term, (List<Type> Around, Type Type, int Levels) told, List<ulong> spelled)
    {
        var (around, type, levels) = told;
        var at = Tops(around, type, levels).IndexOf(TopOf(term));
        if (at < 0)
        {
            return false;
        }
        spelled.Add((ulong)at);
        switch (term, type)
        {
            case (Abs(var from, var body), FunType(_, var to)):
                around.Add(from);
                var done = ValidSpelled(body, (around, to, levels), spelled);
                around.RemoveAt(around.Count - 1);
                return done;
            case (App(var function, var argument), _):
                return argument.TypeIn(around) is { } argumentType
                    && TypeSpelled(argumentType, TypeLevels, spelled)
                    && ValidSpelled(function, (around, Type.Fun(argumentType, type), levels - 1), spelled)
                    && ValidSpelled(argument, (around, argumentType, levels - 1), spelled);
            default:
                return true;
        }
    }
}

/// <summary>The terms drawn in C#: by type with <c>Any</c>, and well typed with <c>Recursive</c>.</summary>
internal static class CSharpTermWays
{
    internal static readonly TermWays Ways = new(Terms);

    /// <summary>The types as a person has them, whose <c>Any</c> draws the terms.</summary>
    internal abstract record AnyType
    {
        internal abstract Type Type();
    }

    internal sealed record AnyBool : AnyType
    {
        internal override Type Type() => Lambda.Type.Bool;
    }

    internal sealed record AnyFun(AnyType From, AnyType To) : AnyType
    {
        internal override Type Type() => Lambda.Type.Fun(From.Type(), To.Type());
    }

    internal abstract record AnyTerm
    {
        internal abstract Term Term();
    }

    internal sealed record AnyVar(uint N) : AnyTerm
    {
        // One past an int is bound by nothing, as the most an int holds isn't either.
        internal override Term Term() => new Var(N > int.MaxValue ? int.MaxValue : (int)N);
    }

    internal sealed record AnyBoolTerm(bool B) : AnyTerm
    {
        internal override Term Term() => new BoolTerm(B);
    }

    internal sealed record AnyAbs(AnyType From, AnyTerm Body) : AnyTerm
    {
        internal override Term Term() => new Abs(From.Type(), Body.Term());
    }

    internal sealed record AnyApp(AnyTerm Function, AnyTerm Argument) : AnyTerm
    {
        internal override Term Term() => new App(Function.Term(), Argument.Term());
    }

    private static Domain<Term> Terms(TermWay way) => way == TermWay.Any
        ? Any<AnyTerm>().Map(term => term.Term())
        : Domain(source => source.Draw(ValidTerm(source.Draw(ValidType()))));

    /// <summary>A type, each branch told how many levels are left.</summary>
    internal static Domain<Type> ValidType() =>
        Recursive<int, Type>(TermWays.TypeLevels, (levels, inner) => Domain(source =>
        {
            if (levels == 0 || !source.Flag(TermWays.TypeGrows))
            {
                return Type.Bool;
            }
            var from = source.Draw(inner(levels - 1));
            return Type.Fun(from, source.Draw(inner(levels - 1)));
        }));

    /// <summary>
    /// A term of type <paramref name="type"/>, each branch told the binders' types around it,
    /// the type to have, and how many levels are left.
    /// </summary>
    private static Domain<Term> ValidTerm(Type type) =>
        Recursive<(Type[] Around, Type Type, int Levels), Term>(([], type, TermWays.Levels), (told, inner) => Domain<Term>(source =>
        {
            var (around, wanted, levels) = told;
            var tops = TermWays.Tops(around, wanted, levels);
            var top = tops[source.Draw(Integers().AtLeast(0).AtMost(tops.Count - 1))];
            switch (top.Kind, wanted)
            {
                case ("var", _):
                    return new Var(top.N);
                case ("bool", _):
                    return new BoolTerm(top.B);
                case ("abs", FunType(var from, var to)):
                    return new Abs(from, source.Draw(inner(([.. around, from], to, levels))));
                default:
                    var argument = source.Draw(ValidType());
                    var function = source.Draw(inner((around, Type.Fun(argument, wanted), levels - 1)));
                    return new App(function, source.Draw(inner((around, argument, levels - 1))));
            }
        }));
}
