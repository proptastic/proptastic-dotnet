using System;
using System.Collections.Generic;
using System.Linq;

namespace Proptastic.Evaluating.SystemF;

/// <summary>System F with subtyping's tasks: reducing a term leaves it a type below its own.</summary>
internal sealed class Fsub : IBenchmark<Term, FsubSearch>
{
    internal static readonly Fsub Program = new();

    /// <summary>The most steps <c>MultiPreserve</c> takes, and the largest term it takes another from: a step can double a term.</summary>
    private const int Steps = 40;

    private const int Largest = 1_000;

    public string Name => "fsub";

    public int Everyday => 2;

    public IReadOnlyList<Planted<Term>> Tasks() => Answers.Tasks("fsub.txt", Term.Read);

    /// <summary>Whether the program, its bug planted, finds a type for the term.</summary>
    public bool Valid(Planted<Term> task, Term input) => Around.Nothing(task.Bug).TypeOf(input) is not null;

    /// <summary>Reducing a term leaves it a type below its own: by one step, or by as many as there are.</summary>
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
        var around = Around.Nothing(task.Bug);
        return around.TypeOf(reduced) is { } after && around.TypeOf(input) is { } before && around.IsBelow(after, before);
    }

    public int Size(Term input) => input.Size;

    public FsubSearch Known() => new();

    public List<Term>? Smallest(Planted<Term> task, int most, FsubSearch known)
    {
        for (var size = 0; size <= most; size++)
        {
            var failures = known.Of((0, 0), size).Where(term => Valid(task, term) && !Holds(task, term)).ToList();
            if (failures.Count > 0)
            {
                return failures;
            }
        }
        return null;
    }

    public IReadOnlyList<Term> Ours(Planted<Term> task) => Answers.For("fsub-ties.txt", task, Term.Read);
}

/// <summary>Every type and term of each size under each number of binders, kept, as larger ones hold them.</summary>
internal sealed class FsubSearch
{
    private readonly Dictionary<(int Binders, int Size), List<Type>> types = [];

    private readonly Dictionary<(int Types, int Vars, int Size), List<Term>> terms = [];

    internal List<Type> Types(int binders, int size)
    {
        if (types.TryGetValue((binders, size), out var known))
        {
            return known;
        }
        var all = Enumerable.Range(0, binders).Select(n => (Type)new TVar(n)).Append(Type.Top).Where(type => type.Size == size).ToList();
        for (var part = 0; part < size; part++)
        {
            var (ones, rest) = (Types(binders, part), size - 1 - part);
            var (to, bodies) = (Types(binders, rest), Types(binders + 1, rest));
            all.AddRange(Pairs(ones, to, (one, other) => new Arr(one, other)));
            all.AddRange(Pairs(ones, bodies, (bound, body) => new All(bound, body)));
        }
        types[(binders, size)] = all;
        return all;
    }

    /// <summary>
    /// All but the ones that apply a term abstraction to a type or a type abstraction to a term,
    /// which never have a type.
    /// </summary>
    internal List<Term> Of((int Types, int Vars) binders, int size)
    {
        var (tys, vars) = binders;
        if (terms.TryGetValue((tys, vars, size), out var known))
        {
            return known;
        }
        var all = Enumerable.Range(0, vars).Select(n => (Term)new Var(n)).Where(term => term.Size == size).ToList();
        for (var part = 0; part < size; part++)
        {
            var (typesOf, rest) = (Types(tys, part), size - 1 - part);
            all.AddRange(Pairs(typesOf, Of((tys, vars + 1), rest), (type, body) => new Abs(type, body)));
            all.AddRange(Pairs(typesOf, Of((tys + 1, vars), rest), (bound, body) => new TAbs(bound, body)));
            var functions = Of((tys, vars), rest);
            all.AddRange(Pairs(functions.Where(term => term is not Abs).ToList(), typesOf, (function, type) => new TApp(function, type)));
            all.AddRange(Pairs(functions.Where(term => term is not TAbs).ToList(), Of((tys, vars), part), (function, argument) => new App(function, argument)));
        }
        terms[(tys, vars, size)] = all;
        return all;
    }

    /// <summary>What <paramref name="make"/> makes of each of <paramref name="ones"/> with each of <paramref name="others"/>.</summary>
    private static IEnumerable<TMade> Pairs<TOne, TOther, TMade>(List<TOne> ones, List<TOther> others, Func<TOne, TOther, TMade> make) =>
        ones.SelectMany(one => others.Select(other => make(one, other)));
}
