using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Proptastic.Evaluating.Lambda;

/// <summary>A type of the simply typed lambda calculus with booleans.</summary>
internal abstract record Type : ILabels
{
    internal static readonly Type Bool = new BoolType();

    internal static Type Fun(Type from, Type to) => new FunType(from, to);

    internal abstract int Size { get; }

    public abstract void Label(Labelled all);
}

internal sealed record BoolType : Type
{
    internal override int Size => 0;

    public override void Label(Labelled all) => all.Word("TBool", _ => { });

    /// <summary>As the paper prints one.</summary>
    public override string ToString() => "(TBool)";
}

internal sealed record FunType(Type From, Type To) : Type
{
    internal override int Size => 1 + From.Size + To.Size;

    public override void Label(Labelled all) => all.Word("TFun", all =>
    {
        From.Label(all);
        To.Label(all);
    });

    /// <summary>As the paper prints one: <c>(TFun (TBool) (TBool))</c>.</summary>
    public override string ToString() => $"(TFun {From} {To})";
}

/// <summary>
/// A term of the simply typed lambda calculus with booleans, its variables counted from the
/// nearest binder: from textbook definitions, each bug worked out from its name and the answer the
/// paper prints.
/// </summary>
internal abstract record Term : ILabels
{
    /// <summary>1 for each part that has parts, and each number, as a tree's size.</summary>
    internal abstract int Size { get; }

    public abstract void Label(Labelled all);

    /// <summary>Its type where <paramref name="around"/> are the types of the binders around it, the nearest last.</summary>
    internal abstract Type? TypeIn(List<Type> around);

    /// <summary>The term the paper prints as <paramref name="text"/>: its brackets only group, as each word takes a set number of parts.</summary>
    internal static Term Read(string text)
    {
        var words = new Queue<string>(text.Split(['(', ')', ' '], StringSplitOptions.RemoveEmptyEntries));
        var term = ReadTerm(words);
        return words.Count == 0 ? term : throw new FormatException(text);
    }

    private static Term ReadTerm(Queue<string> words) => words.Dequeue() switch
    {
        "Var" => new Var(int.Parse(words.Dequeue(), CultureInfo.InvariantCulture)),
        "Bool" => new BoolTerm(words.Dequeue() == "#t"),
        "Abs" => new Abs(ReadType(words), ReadTerm(words)),
        "App" => new App(ReadTerm(words), ReadTerm(words)),
        var other => throw new FormatException($"no term is {other}"),
    };

    private static Type ReadType(Queue<string> words) => words.Dequeue() switch
    {
        "TBool" => Type.Bool,
        "TFun" => Type.Fun(ReadType(words), ReadType(words)),
        var other => throw new FormatException($"no type is {other}"),
    };
}

/// <summary>How many binders are between it and its own: below 0 only where a bug made it so.</summary>
internal sealed record Var(int N) : Term
{
    internal override int Size => 1 + Math.Abs(N);

    public override void Label(Labelled all) => all.Word("Var", all => all.Number(N));

    internal override Type? TypeIn(List<Type> around) => N >= 0 && N < around.Count ? around[around.Count - 1 - N] : null;

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"(Var {N})");
}

internal sealed record BoolTerm(bool B) : Term
{
    internal override int Size => 1 + (B ? 1 : 0);

    public override void Label(Labelled all) => all.Word("Bool", all => all.Number(B ? 1 : 0));

    internal override Type? TypeIn(List<Type> around) => Type.Bool;

    public override string ToString() => B ? "(Bool #t)" : "(Bool #f)";
}

internal sealed record Abs(Type From, Term Body) : Term
{
    internal override int Size => 1 + From.Size + Body.Size;

    public override void Label(Labelled all) => all.Word("Abs", all =>
    {
        From.Label(all);
        Body.Label(all);
    });

    internal override Type? TypeIn(List<Type> around)
    {
        around.Add(From);
        var to = Body.TypeIn(around);
        around.RemoveAt(around.Count - 1);
        return to is null ? null : Type.Fun(From, to);
    }

    public override string ToString() => $"(Abs {From} {Body})";
}

internal sealed record App(Term Function, Term Argument) : Term
{
    internal override int Size => 1 + Function.Size + Argument.Size;

    public override void Label(Labelled all) => all.Word("App", all =>
    {
        Function.Label(all);
        Argument.Label(all);
    });

    internal override Type? TypeIn(List<Type> around) =>
        Function.TypeIn(around) is FunType(var from, var to) && Argument.TypeIn(around) is { } argument && argument == from ? to : null;

    public override string ToString() => $"(App {Function} {Argument})";
}

/// <summary>How one term reduces, with a bug planted.</summary>
internal static class Reduction
{
    /// <summary>The term with each variable bound the move's binders out or further moved by it.</summary>
    internal static Term Shift(string bug, (int From, int By) move, Term term) => term switch
    {
        Var(var n) => new Var(Stays(bug, n, move.From) ? n : n + move.By),
        Abs(var type, var body) => new Abs(type, Shift(bug, (bug == "shift_abs_no_incr" ? move.From : move.From + 1, move.By), body)),
        App(var function, var argument) => new App(Shift(bug, move, function), Shift(bug, move, argument)),
        _ => term,
    };

    private static bool Stays(string bug, int n, int from) => bug switch
    {
        "shift_var_none" => true,
        "shift_var_all" => false,
        "shift_var_leq" => n <= from,
        _ => n < from,
    };

    /// <summary>The term with <paramref name="with"/> in place of the variable <paramref name="at"/>.</summary>
    internal static Term Subst(string bug, int at, Term with, Term term) => term switch
    {
        Var(var n) => bug switch
        {
            "subst_var_all" => with,
            "subst_var_none" => term,
            _ => n == at ? with : term,
        },
        Abs(var type, var body) => new Abs(
            type,
            Subst(bug, bug == "subst_abs_no_incr" ? at : at + 1, bug == "subst_abs_no_shift" ? with : Shift(bug, (0, 1), with), body)),
        App(var function, var argument) => new App(Subst(bug, at, with, function), Subst(bug, at, with, argument)),
        _ => term,
    };

    /// <summary>
    /// An abstraction's body given its argument: moved in under the binder, put in, and the whole
    /// moved back out, as the binder goes.
    /// </summary>
    private static Term Applied(string bug, Term body, Term argument) => bug switch
    {
        // Neither move: the printed answer passes where only the first is left out.
        "substTop_no_shift" => Subst(bug, 0, argument, body),
        "substTop_no_shift_back" => Subst(bug, 0, Shift(bug, (0, 1), argument), body),
        _ => Shift(bug, (0, -1), Subst(bug, 0, Shift(bug, (0, 1), argument), body)),
    };

    /// <summary>One step: the leftmost, outermost application of an abstraction, under binders too, as the printed answers need.</summary>
    internal static Term? Step(string bug, Term term) => term switch
    {
        Abs(var type, var body) => Step(bug, body) is { } next ? new Abs(type, next) : null,
        App(Abs(_, var body), var argument) => Applied(bug, body, argument),
        App(var function, var argument) => Step(bug, function) is { } left ? new App(left, argument)
            : Step(bug, argument) is { } right ? new App(function, right) : null,
        _ => null,
    };
}

/// <summary>The simply typed lambda calculus's tasks: reducing a term keeps its type.</summary>
internal sealed class Stlc : IBenchmark<Term, StlcSearch>
{
    internal static readonly Stlc Program = new();

    /// <summary>The most steps <c>MultiPreserve</c> takes, and the largest term it takes another from: a step can double a term.</summary>
    private const int Steps = 40;

    private const int Largest = 1_000;

    public string Name => "stlc";

    public int Everyday => 1;

    public int EverydayTries => 20_000;

    public IReadOnlyList<Planted<Term>> Tasks() => Answers.Tasks("stlc.txt", Term.Read);

    public bool Valid(Planted<Term> task, Term input) => input.TypeIn([]) is not null;

    /// <summary>Reducing a term keeps its type: by one step, or by as many as there are.</summary>
    public bool Holds(Planted<Term> task, Term input)
    {
        var steps = task.Property switch
        {
            "SinglePreserve" => 1,
            "MultiPreserve" => Steps,
            var other => throw new ArgumentException($"no property is {other}"),
        };
        var reduced = input;
        for (var each = 0; each < steps && reduced.Size <= Largest && Reduction.Step(task.Bug, reduced) is { } next; each++)
        {
            reduced = next;
        }
        return reduced.TypeIn([]) == input.TypeIn([]);
    }

    public int Size(Term input) => input.Size;

    public StlcSearch Known() => new();

    public List<Term>? Smallest(Planted<Term> task, int most, StlcSearch known)
    {
        for (var size = 0; size <= most; size++)
        {
            var failures = known.Of(0, size).Where(term => Valid(task, term) && !Holds(task, term)).ToList();
            if (failures.Count > 0)
            {
                return failures;
            }
        }
        return null;
    }
}

/// <summary>Every term of each size under each number of binders, kept, as larger ones hold them.</summary>
internal sealed class StlcSearch
{
    private readonly Dictionary<(int Binders, int Size), List<Term>> known = [];

    internal List<Term> Of(int binders, int size)
    {
        if (known.TryGetValue((binders, size), out var terms))
        {
            return terms;
        }
        terms = [.. Enumerable.Range(0, binders).Select(n => (Term)new Var(n)).Append(new BoolTerm(false)).Append(new BoolTerm(true)).Where(term => term.Size == size)];
        for (var part = 0; part < size; part++)
        {
            foreach (var from in Types(part))
            {
                terms.AddRange(Of(binders + 1, size - 1 - part).Select(body => new Abs(from, body)));
            }
            var arguments = Of(binders, size - 1 - part);
            terms.AddRange(Of(binders, part).SelectMany(function => arguments.Select(argument => new App(function, argument))));
        }
        known[(binders, size)] = terms;
        return terms;
    }

    /// <summary>Every type of <paramref name="size"/>.</summary>
    internal static List<Type> Types(int size) =>
        size == 0 ? [Type.Bool]
        : [.. Enumerable.Range(0, size).SelectMany(part => Types(part).SelectMany(from => Types(size - 1 - part).Select(to => Type.Fun(from, to))))];
}
