namespace Proptastic.Evaluating.SystemF;

/// <summary>
/// How types and terms of System F move and are replaced, and how a term reduces, with a bug
/// planted. Finding a term's type moves and replaces type variables too, so a bug there is in the
/// types as well: some printed answers fail only then.
/// </summary>
internal static class Reduction
{
    private static int One(bool moves) => moves ? 1 : 0;

    /// <summary>The type with each variable bound <paramref name="from"/> type binders out or further moved one more.</summary>
    internal static Type TShift(string bug, int from, Type type) => type switch
    {
        TVar(var n) => new TVar(n + One(bug switch
        {
            "tshift_tvar_all" => true,
            "tshift_tvar_no_incr" => false,
            _ => n >= from,
        })),
        Arr(var one, var other) => new Arr(TShift(bug, from, one), TShift(bug, from, other)),
        All(var bound, var body) => new All(TShift(bug, from, bound), TShift(bug, from + One(bug != "tshift_all_no_incr"), body)),
        _ => type,
    };

    /// <summary>The type with <paramref name="with"/> in place of the variable <paramref name="at"/>, whose binder goes.</summary>
    internal static Type TSubst(string bug, int at, Type with, Type type) => type switch
    {
        TVar(var n) when n == at => with,
        TVar(var n) => new TVar(n - One(bug switch
        {
            "tsubst_tvar_flip" => n < at,
            "tsubst_tvar_no_shift" => false,
            "tsubst_tvar_over_shift" => true,
            _ => n > at,
        })),
        Arr(var one, var other) => new Arr(TSubst(bug, at, with, one), TSubst(bug, at, with, other)),
        All(var bound, var body) => new All(
            TSubst(bug, at, with, bound),
            TSubst(bug, at + 1, bug == "tsubst_all_no_tshift" ? with : TShift(bug, 0, with), body)),
        _ => type,
    };

    /// <summary>The term with each term variable bound <paramref name="from"/> term binders out or further moved one more.</summary>
    private static Term Shift(string bug, int from, Term term) => term switch
    {
        Var(var n) => new Var(n + One(bug switch
        {
            "shift_var_all" => true,
            "shift_var_no_incr" => false,
            _ => n >= from,
        })),
        Abs(var type, var body) => new Abs(type, Shift(bug, from + One(bug != "shift_abs_no_incr"), body)),
        App(var one, var other) => new App(Shift(bug, from, one), Shift(bug, from, other)),
        TAbs(var bound, var body) => new TAbs(bound, Shift(bug, from, body)),
        TApp(var function, var type) => new TApp(Shift(bug, from, function), type),
        _ => term,
    };

    /// <summary>The term with each type variable bound <paramref name="from"/> type binders out or further moved one more.</summary>
    private static Term ShiftTyp(string bug, int from, Term term) => term switch
    {
        Abs(var type, var body) => new Abs(TShift(bug, from, type), ShiftTyp(bug, from, body)),
        App(var one, var other) => new App(ShiftTyp(bug, from, one), ShiftTyp(bug, from, other)),
        TAbs(var bound, var body) => new TAbs(TShift(bug, from, bound), ShiftTyp(bug, from + One(bug != "shift_typ_tabs_no_incr"), body)),
        TApp(var function, var type) => new TApp(ShiftTyp(bug, from, function), TShift(bug, from, type)),
        _ => term,
    };

    /// <summary>The term with <paramref name="with"/> in place of the term variable <paramref name="at"/>, whose binder goes.</summary>
    private static Term Subst(string bug, int at, Term with, Term term) => term switch
    {
        Var(var n) when n == at => with,
        Var(var n) => new Var(n - One(bug switch
        {
            "subst_var_flip" => n < at,
            "subst_var_no_decr" => false,
            _ => n > at,
        })),
        Abs(var type, var body) => new Abs(
            type,
            Subst(bug, at + One(bug != "subst_abs_no_incr"), bug == "subst_abs_no_shift" ? with : Shift(bug, 0, with), body)),
        App(var one, var other) => new App(Subst(bug, at, with, one), Subst(bug, at, with, other)),
        TAbs(var bound, var body) => new TAbs(bound, Subst(bug, at, bug == "subst_tabs_no_shift" ? with : ShiftTyp(bug, 0, with), body)),
        TApp(var function, var type) => new TApp(Subst(bug, at, with, function), type),
        _ => term,
    };

    /// <summary>The term with <paramref name="with"/> in place of the type variable <paramref name="at"/>, whose binder goes.</summary>
    private static Term SubstTyp(string bug, int at, Type with, Term term) => term switch
    {
        Abs(var type, var body) => new Abs(TSubst(bug, at, with, type), SubstTyp(bug, at, with, body)),
        App(var one, var other) => new App(SubstTyp(bug, at, with, one), SubstTyp(bug, at, with, other)),
        TAbs(var bound, var body) => new TAbs(
            TSubst(bug, at, with, bound),
            SubstTyp(bug, at + One(bug != "subst_typ_tabs_no_incr"), bug == "subst_typ_tabs_no_shift" ? with : TShift(bug, 0, with), body)),
        TApp(var function, var type) => new TApp(SubstTyp(bug, at, with, function), TSubst(bug, at, with, type)),
        _ => term,
    };

    /// <summary>One step: the leftmost, outermost application of an abstraction, under binders too, as the printed answers need.</summary>
    internal static Term? Step(string bug, Term term) => term switch
    {
        Abs(var type, var body) => Step(bug, body) is { } next ? new Abs(type, next) : null,
        TAbs(var bound, var body) => Step(bug, body) is { } next ? new TAbs(bound, next) : null,
        App(Abs(_, var body), var argument) => Subst(bug, 0, argument, body),
        App(var function, var argument) => Step(bug, function) is { } left ? new App(left, argument)
            : Step(bug, argument) is { } right ? new App(function, right) : null,
        TApp(TAbs(_, var body), var type) => SubstTyp(bug, 0, type, body),
        TApp(var function, var type) => Step(bug, function) is { } next ? new TApp(next, type) : null,
        _ => null,
    };
}
