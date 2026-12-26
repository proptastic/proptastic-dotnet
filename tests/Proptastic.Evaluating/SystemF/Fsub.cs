using System;
using System.Collections.Generic;
using System.Globalization;

namespace Proptastic.Evaluating.SystemF;

/// <summary>A type of System F with subtyping, its variables counted from the nearest type binder.</summary>
internal abstract record Type : ILabels
{
    internal static readonly Type Top = new TopType();

    internal abstract int Size { get; }

    public abstract void Label(Labelled all);

    /// <summary>Whether each of its variables is bound by one of the <paramref name="binders"/> around it, or in it.</summary>
    internal abstract bool IsClosed(int binders);
}

internal sealed record TopType : Type
{
    internal override int Size => 0;

    public override void Label(Labelled all) => all.Word("Top", _ => { });

    internal override bool IsClosed(int binders) => true;

    public override string ToString() => "Top";
}

/// <summary>How many type binders are between it and its own: below 0 only where a bug made it so.</summary>
internal sealed record TVar(int N) : Type
{
    internal override int Size => 1 + Math.Abs(N);

    public override void Label(Labelled all) => all.Word("TVar", all => all.Number(N));

    internal override bool IsClosed(int binders) => N >= 0 && N < binders;

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"(TVar {N})");
}

internal sealed record Arr(Type From, Type To) : Type
{
    internal override int Size => 1 + From.Size + To.Size;

    public override void Label(Labelled all) => all.Word("Arr", all =>
    {
        From.Label(all);
        To.Label(all);
    });

    internal override bool IsClosed(int binders) => From.IsClosed(binders) && To.IsClosed(binders);

    public override string ToString() => $"(Arr {From} {To})";
}

/// <summary>A bound, and a type under a variable that has it.</summary>
internal sealed record All(Type Bound, Type Body) : Type
{
    internal override int Size => 1 + Bound.Size + Body.Size;

    public override void Label(Labelled all) => all.Word("All", all =>
    {
        Bound.Label(all);
        Body.Label(all);
    });

    internal override bool IsClosed(int binders) => Bound.IsClosed(binders) && Body.IsClosed(binders + 1);

    public override string ToString() => $"(All {Bound} {Body})";
}

/// <summary>
/// A term of System F with subtyping, its type variables and its term variables counted apart,
/// each from the nearest binder of its kind: from textbook definitions, each bug worked out from
/// its name and the answer the paper prints.
/// </summary>
internal abstract record Term : ILabels
{
    /// <summary>1 for each part that has parts, and each number, as a tree's size.</summary>
    internal abstract int Size { get; }

    public abstract void Label(Labelled all);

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
        "Abs" => new Abs(ReadType(words), ReadTerm(words)),
        "App" => new App(ReadTerm(words), ReadTerm(words)),
        "TAbs" => new TAbs(ReadType(words), ReadTerm(words)),
        "TApp" => new TApp(ReadTerm(words), ReadType(words)),
        var other => throw new FormatException($"no term is {other}"),
    };

    private static Type ReadType(Queue<string> words) => words.Dequeue() switch
    {
        "Top" => Type.Top,
        "TVar" => new TVar(int.Parse(words.Dequeue(), CultureInfo.InvariantCulture)),
        "Arr" => new Arr(ReadType(words), ReadType(words)),
        "All" => new All(ReadType(words), ReadType(words)),
        var other => throw new FormatException($"no type is {other}"),
    };
}

/// <summary>How many term binders are between it and its own.</summary>
internal sealed record Var(int N) : Term
{
    internal override int Size => 1 + Math.Abs(N);

    public override void Label(Labelled all) => all.Word("Var", all => all.Number(N));

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"(Var {N})");
}

internal sealed record Abs(Type From, Term Body) : Term
{
    internal override int Size => 1 + From.Size + Body.Size;

    public override void Label(Labelled all) => all.Word("Abs", all =>
    {
        From.Label(all);
        Body.Label(all);
    });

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

    public override string ToString() => $"(App {Function} {Argument})";
}

internal sealed record TAbs(Type Bound, Term Body) : Term
{
    internal override int Size => 1 + Bound.Size + Body.Size;

    public override void Label(Labelled all) => all.Word("TAbs", all =>
    {
        Bound.Label(all);
        Body.Label(all);
    });

    public override string ToString() => $"(TAbs {Bound} {Body})";
}

internal sealed record TApp(Term Function, Type Argument) : Term
{
    internal override int Size => 1 + Argument.Size + Function.Size;

    public override void Label(Labelled all) => all.Word("TApp", all =>
    {
        Function.Label(all);
        Argument.Label(all);
    });

    public override string ToString() => $"(TApp {Function} {Argument})";
}
