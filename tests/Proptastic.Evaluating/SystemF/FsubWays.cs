using System;
using System.Collections.Generic;
using System.Linq;
using static Proptastic.Properties;

namespace Proptastic.Evaluating.SystemF;

/// <summary>
/// System F terms drawn two ways, as a person would write them, and the simplest choices that
/// draw a given one. The ways are each language's; what a well-typed draw may pick, and the
/// spellings, are shared.
/// </summary>
internal sealed class FsubWays(Func<TermWay, Domain<Term>> terms) : IWays<Term, TermWay>
{
    /// <summary>How many levels a drawn type has below its top at most.</summary>
    internal const int TypeLevels = 2;

    /// <summary>
    /// How many levels a drawn term has at most, counting applications, and abstractions where any
    /// term will do: a function's own are as many as its type has.
    /// </summary>
    internal const int Levels = 5;

    internal Domain<Term> Terms(TermWay way) => terms(way);

    public Domain<Term> Inputs(TermWay way, Planted<Term> task) => Terms(way);

    /// <summary>What a type's top may be: Top, a variable, an arrow or an <c>All</c>.</summary>
    internal sealed record TypeTop(string Kind, int N = 0);

    internal static List<TypeTop> TypeTops(int binders, int levels)
    {
        var tops = new List<TypeTop> { new("top") };
        tops.AddRange(Enumerable.Range(0, binders).Select(n => new TypeTop("var", n)));
        if (levels > 0)
        {
            tops.AddRange([new("arr"), new("all")]);
        }
        return tops;
    }

    /// <summary>Whether abstractions around a variable, if that, make a term of a type below <paramref name="type"/>.</summary>
    internal static bool HasTerm(Around around, Type type) =>
        around.Vars.Any(var => around.IsBelow(var, type)) || CanAbstract(around, type);

    /// <summary>Whether an abstraction can have a type below <paramref name="type"/>: what it holds needs a term too.</summary>
    internal static bool CanAbstract(Around around, Type type) => type switch
    {
        TopType => true,
        Arr(var from, var to) => HasTerm(around.WithVar(from), to),
        All(var bound, var body) => HasTerm(around.WithBound(bound), body),
        _ => false,
    };

    /// <summary>What a term's top may be: a variable, an abstraction of either kind, or an application of either.</summary>
    internal sealed record Top(string Kind, int N = 0);

    internal static readonly Top AbsTop = new("abs");

    internal static readonly Top TAbsTop = new("tabs");

    internal static readonly Top AppTop = new("app");

    internal static readonly Top TAppTop = new("tapp");

    /// <summary>The tops a term of a type below <paramref name="type"/> may have, the simplest first: there is one, as <see cref="HasTerm"/> says of it.</summary>
    internal static List<Top> Tops(Around around, Type type, int levels)
    {
        var tops = Enumerable.Range(0, around.Vars.Count).Where(n => around.IsBelow(around.Vars[around.Vars.Count - 1 - n], type)).Select(n => new Top("var", n)).ToList();
        switch (type)
        {
            // The way out where there's no variable yet.
            case TopType when levels == 0 && tops.Count == 0:
                tops.Add(AbsTop);
                break;
            case TopType when levels > 0:
                tops.AddRange([AbsTop, TAbsTop]);
                break;
            case Arr when CanAbstract(around, type):
                tops.Add(AbsTop);
                break;
            case All when CanAbstract(around, type):
                tops.Add(TAbsTop);
                break;
        }
        if (levels > 0)
        {
            tops.AddRange([AppTop, TAppTop]);
        }
        return tops;
    }

    /// <summary>
    /// The types of a function that gives <paramref name="type"/> when applied to the type
    /// <paramref name="argument"/>: its bound the widest or the argument itself, and its result the
    /// type, or the type with its variable wherever the argument is; only those that have a term,
    /// as the first does where the type has one.
    /// </summary>
    internal static List<Type> Functions(Around around, Type argument, Type type)
    {
        var bodies = Deduped([Reduction.TShift("", 0, type), Hidden(argument, type, 0)]);
        var bounds = Deduped([Type.Top, argument]);
        return [.. bounds.SelectMany(bound => bodies.Select(body => (Type)new All(bound, body))).Where(function => HasTerm(around, function))];
    }

    /// <summary>The two, or one where they're the same, as Rust's dedup leaves them.</summary>
    private static List<Type> Deduped(Type[] two) => two[0] == two[1] ? [two[0]] : [.. two];

    /// <summary>
    /// The type under one more binder, <paramref name="under"/> binders further out, whose variable
    /// is wherever <paramref name="argument"/> was.
    /// </summary>
    internal static Type Hidden(Type argument, Type type, int under)
    {
        var deep = argument;
        for (var each = 0; each < under; each++)
        {
            deep = Reduction.TShift("", 0, deep);
        }
        if (type == deep)
        {
            return new TVar(under);
        }
        return type switch
        {
            TVar(var n) => new TVar(n + (n >= under ? 1 : 0)),
            Arr(var from, var to) => new Arr(Hidden(argument, from, under), Hidden(argument, to, under)),
            All(var bound, var body) => new All(Hidden(argument, bound, under), Hidden(argument, body, under + 1)),
            _ => type,
        };
    }

    public IEnumerable<ulong[]> Spellings(TermWay way, Planted<Term> task, Term input)
    {
        if (way == TermWay.Any)
        {
            var spelled = new List<ulong>();
            AnySpelled(input, spelled);
            return [[.. spelled]];
        }
        return FsubSpeller.Spelled(input) is { } simplest ? [simplest] : [];
    }

    private static void AnySpelled(Term term, List<ulong> spelled)
    {
        switch (term)
        {
            case Var(var n):
                spelled.AddRange([0, (ulong)Math.Abs((long)n)]);
                break;
            case App(var function, var argument):
                spelled.Add(2);
                AnySpelled(function, spelled);
                AnySpelled(argument, spelled);
                break;
            default:
                TypedSpelled(term, spelled);
                break;
        }
    }

    /// <summary>A term that holds a type, an abstraction, a type abstraction or a type application, spelled.</summary>
    private static void TypedSpelled(Term term, List<ulong> spelled)
    {
        switch (term)
        {
            case Abs(var type, var body):
                spelled.Add(1);
                AnyTypeSpelled(type, spelled);
                AnySpelled(body, spelled);
                break;
            case TAbs(var bound, var body):
                spelled.Add(3);
                AnyTypeSpelled(bound, spelled);
                AnySpelled(body, spelled);
                break;
            case TApp(var function, var type):
                spelled.Add(4);
                AnySpelled(function, spelled);
                AnyTypeSpelled(type, spelled);
                break;
        }
    }

    private static void AnyTypeSpelled(Type type, List<ulong> spelled)
    {
        switch (type)
        {
            case TVar(var n):
                spelled.AddRange([1, (ulong)Math.Abs((long)n)]);
                break;
            case Arr(var one, var other):
                spelled.Add(2);
                AnyTypeSpelled(one, spelled);
                AnyTypeSpelled(other, spelled);
                break;
            case All(var one, var other):
                spelled.Add(3);
                AnyTypeSpelled(one, spelled);
                AnyTypeSpelled(other, spelled);
                break;
            default:
                spelled.Add(0);
                break;
        }
    }
}

/// <summary>The terms drawn in C#: by type with <c>Any</c>, and well typed with <c>Recursive</c>.</summary>
internal static class CSharpFsubWays
{
    internal static readonly FsubWays Ways = new(Terms);

    /// <summary>The types as a person has them, whose <c>Any</c> draws the terms.</summary>
    internal abstract record AnyType
    {
        internal abstract Type Type();
    }

    internal sealed record AnyTop : AnyType
    {
        internal override Type Type() => SystemF.Type.Top;
    }

    internal sealed record AnyTVar(uint N) : AnyType
    {
        internal override Type Type() => new TVar(Index(N));
    }

    internal sealed record AnyArr(AnyType From, AnyType To) : AnyType
    {
        internal override Type Type() => new Arr(From.Type(), To.Type());
    }

    internal sealed record AnyAll(AnyType Bound, AnyType Body) : AnyType
    {
        internal override Type Type() => new All(Bound.Type(), Body.Type());
    }

    internal abstract record AnyTerm
    {
        internal abstract Term Term();
    }

    internal sealed record AnyVar(uint N) : AnyTerm
    {
        internal override Term Term() => new Var(Index(N));
    }

    internal sealed record AnyAbs(AnyType From, AnyTerm Body) : AnyTerm
    {
        internal override Term Term() => new Abs(From.Type(), Body.Term());
    }

    internal sealed record AnyApp(AnyTerm Function, AnyTerm Argument) : AnyTerm
    {
        internal override Term Term() => new App(Function.Term(), Argument.Term());
    }

    internal sealed record AnyTAbs(AnyType Bound, AnyTerm Body) : AnyTerm
    {
        internal override Term Term() => new TAbs(Bound.Type(), Body.Term());
    }

    internal sealed record AnyTApp(AnyTerm Function, AnyType Type) : AnyTerm
    {
        internal override Term Term() => new TApp(Function.Term(), Type.Type());
    }

    /// <summary>One past an int is bound by nothing, as the most an int holds isn't either.</summary>
    private static int Index(uint n) => n > int.MaxValue ? int.MaxValue : (int)n;

    private static Domain<Term> Terms(TermWay way) => way == TermWay.Any
        ? Any<AnyTerm>().Map(term => term.Term())
        : Domain(source =>
        {
            var around = Around.Nothing("");
            return source.Draw(ValidTerm(around, WantedType(source, around)));
        });

    /// <summary>One of <paramref name="options"/>, the simplest first: no choice where there's one.</summary>
    private static T Pick<T>(Source source, List<T> options) =>
        options[options.Count == 1 ? 0 : source.Draw(Integers().AtLeast(0).AtMost(options.Count - 1))];

    /// <summary>A type whose variables are all among the binders around it, each branch told how many there are and how many levels are left.</summary>
    private static Domain<Type> ValidType(int binders) =>
        Recursive<(int Binders, int Levels), Type>((binders, FsubWays.TypeLevels), (told, inner) => Domain(source =>
        {
            var (around, levels) = told;
            var top = Pick(source, FsubWays.TypeTops(around, levels));
            switch (top.Kind)
            {
                case "top":
                    return Type.Top;
                case "var":
                    return new TVar(top.N);
                case "arr":
                    var from = source.Draw(inner((around, levels - 1)));
                    return new Arr(from, source.Draw(inner((around, levels - 1))));
                default:
                    var bound = source.Draw(inner((around, levels - 1)));
                    return new All(bound, source.Draw(inner((around + 1, levels - 1))));
            }
        }));

    /// <summary>
    /// A type to ask for a term of: the widest in place of one that no term has, as nothing makes a
    /// term of a type variable's type but another variable.
    /// </summary>
    private static Type WantedType(Source source, Around around)
    {
        var type = source.Draw(ValidType(around.Bounds.Count));
        return FsubWays.HasTerm(around, type) ? type : Type.Top;
    }

    /// <summary>
    /// A term of a type below the one told, which has one, each branch told the binders around it,
    /// the type to be below, and how many levels are left.
    /// </summary>
    private static Domain<Term> ValidTerm(Around around, Type type) =>
        Recursive<(Around Around, Type Type, int Levels), Term>((around, type, FsubWays.Levels), (told, inner) => Domain(source =>
            Drawn(source, told, inner)));

    private static Term Drawn(Source source, (Around Around, Type Type, int Levels) told, Func<(Around, Type, int), Domain<Term>> inner)
    {
        var (around, type, levels) = told;
        Term Within(Around within, Type wanted, int deep) => source.Draw(inner((within, wanted, deep)));
        var top = Pick(source, FsubWays.Tops(around, type, levels));
        switch (top.Kind, type)
        {
            case ("var", _):
                return new Var(top.N);
            case ("abs", Arr(var from, var to)):
                return new Abs(from, Within(around.WithVar(from), to, levels));
            case ("abs", _):
                var argument = source.Draw(ValidType(around.Bounds.Count));
                return new Abs(argument, Within(around.WithVar(argument), Type.Top, Math.Max(levels - 1, 0)));
            case ("tabs", All(var bound, var to)):
                return new TAbs(bound, Within(around.WithBound(bound), to, levels));
            case ("tabs", _):
                var given = source.Draw(ValidType(around.Bounds.Count));
                return new TAbs(given, Within(around.WithBound(given), Type.Top, levels - 1));
            case ("app", _):
                return Applied(source, told, Within);
            default:
                return TypeApplied(source, told, Within);
        }
    }

    /// <summary>A function to a type below the one told, applied to an argument of the type it takes.</summary>
    private static App Applied(Source source, (Around Around, Type Type, int Levels) told, Func<Around, Type, int, Term> within)
    {
        var (around, type, levels) = told;
        var wanted = WantedType(source, around);
        var function = within(around, new Arr(wanted, type), levels - 1);
        return new App(function, within(around, wanted, levels - 1));
    }

    /// <summary>A type abstraction applied to a type argument, the whole below the type told.</summary>
    private static TApp TypeApplied(Source source, (Around Around, Type Type, int Levels) told, Func<Around, Type, int, Term> within)
    {
        var (around, type, levels) = told;
        var typeArgument = source.Draw(ValidType(around.Bounds.Count));
        var whole = Pick(source, FsubWays.Functions(around, typeArgument, type));
        return new TApp(within(around, whole, levels - 1), typeArgument);
    }
}
