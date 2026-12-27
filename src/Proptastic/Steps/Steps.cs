using System;
using System.Collections.Immutable;
using System.Linq;
using Proptastic.Report;
using Proptastic.Stateful;

namespace Proptastic;

public static partial class Properties
{
    /// <summary>
    /// Steps to take on a state, each try on a new one from <paramref name="start"/>:
    /// <c>Steps(() =&gt; new Purse())</c>, then <c>.Step</c>, <c>.When</c> and <c>.Invariant</c>,
    /// and <c>ForAll(…).Check()</c> to run them. A try draws its run ahead of taking it: for each
    /// step a flag saying one more, the step's pick, then its arguments, at most 50 steps, so each
    /// step is a span of the choices and shrinking deletes steps and simplifies arguments as it
    /// would anything else. A step whose precondition doesn't hold is skipped, its choices still
    /// read. The first invariant to break, or step to fail, ends the run.
    /// </summary>
    /// <example>
    /// <code>
    /// var coins = Steps(() => new List&lt;long>())
    ///     .Step("add", Integers&lt;long>().AtLeast(1).AtMost(100),
    ///         (purse, coin) => purse.Add(coin))
    ///     .Step("spend", purse => purse.RemoveAll(coin => coin > 50))
    ///     .Invariant("every coin is worth something", purse => purse.All(coin => coin > 0));
    /// ForAll(coins).Check();
    /// </code>
    /// </example>
    public static Steps<TState> Steps<TState>(Func<TState> start) => new(start);

    /// <summary>
    /// Steps as records: each step one value drawn from <paramref name="steps"/>, such as one of a
    /// few records, taken by <paramref name="take"/> on the state:
    /// <c>Steps(() =&gt; new Bank(), OneOf(Deposits(), Withdrawals()), (bank, operation) =&gt; operation.Apply(bank))</c>.
    /// A failure shows each step as its value, and its pin replays them:
    /// <c>.Example(new Deposit("alice", 1L), …)</c>.
    /// </summary>
    public static Steps<TState> Steps<TState, TStep>(Func<TState> start, Domain<TStep> steps, Action<TState, TStep> take)
    {
        ArgumentNullException.ThrowIfNull(take);
        ArgumentNullException.ThrowIfNull(steps);
        Argument<TStep> argument = steps;
        var adding = new Steps<TState>(start)
            .Adding(new StepName("step", Record: true), [argument.Drawer(typeof(TState))], values => state => take(state, values.At<TStep>(0)), records: true);
        return adding with { RecordType = typeof(TStep), Cases = steps.Cases };
    }

    /// <summary>
    /// Steps as values whose domain draws handles, F#'s <c>Steps.each</c> over a union whose
    /// cases hold them: each drawn as the run takes it, the domain drawing on the run's handles.
    /// </summary>
    internal static Steps<TState> StepsDrawingHandles<TState, TStep>(Func<TState> start, Domain<TStep> steps, Action<TState, TStep> take)
    {
        ArgumentNullException.ThrowIfNull(take);
        ArgumentNullException.ThrowIfNull(steps);
        Argument<TStep> argument = steps;
        var plain = argument.Drawer(typeof(TState));
        var drawer = plain with { Draw = (source, drawing) => StepDrawing.While(drawing, () => plain.Draw(source, drawing)), AsItGoes = true };
        var adding = new Steps<TState>(start)
            .Adding(new StepName("step", Record: true), [drawer], values => state => take(state, values.At<TStep>(0)), records: true);
        return adding with { RecordType = typeof(TStep), Cases = steps.Cases };
    }

}

/// <summary>
/// A stateful test's steps, their preconditions and its invariants, made by <c>Steps(…)</c> and
/// run by <c>ForAll(steps).Check()</c>. Each method returns new steps, so steps can be built up
/// and shared.
/// </summary>
/// <typeparam name="TState">The state the steps are taken on: an object each step changes.</typeparam>
public sealed partial record Steps<TState>
{
    internal Steps(Func<TState> start) => Start = start ?? throw new ArgumentNullException(nameof(start));

    /// <summary>What makes each try's new state.</summary>
    internal Func<TState> Start { get; init; }

    internal ImmutableList<Kind<TState>> Kinds { get; init; } = [];

    internal ImmutableList<(string Name, Func<TState, bool> Holds)> Invariants { get; init; } = [];

    /// <summary>What watches each step taken, as a spec the steps follow does; null when they follow none.</summary>
    internal Watching<TState>? Watching { get; init; }

    /// <summary>Why the steps can't run, the first mistake said: reported when the property runs.</summary>
    private string? refusal;

    /// <summary>Whether they're records, each step shown and pinned as itself.</summary>
    internal bool Records { get; init; }

    /// <summary>The type of the steps as records, which a step pinned by name may name a value of; null for steps by name.</summary>
    internal Type? RecordType { get; init; }

    /// <summary>How many cases the domain of the steps as values draws, as the default tries count them (decision 185); one for steps by name.</summary>
    internal int Cases { get; init; } = 1;

    /// <summary>Whether <paramref name="kind"/> is the steps as values, its domain counting more than one case: so a random run keeps some of its cases (decision 222).</summary>
    internal bool ByCase(Kind<TState> kind) => kind.Name.Record && Cases > 1;

    /// <summary>How many steps there are to pick from: the cases of the steps as values, and one for each step by name.</summary>
    internal int ToPick => Records ? Cases + Kinds.Count - 1 : Kinds.Count;

    /// <summary>Whether a step draws from what the run has done, handles or the state, so a try's steps are drawn as the run takes them (decisions 105, 106 and 167).</summary>
    internal bool AsItGoes => Kinds.Any(kind => kind.AsItGoes);

    /// <summary>Why the steps can't run: a mistake made building them, or no step to take.</summary>
    internal string? Refused => refusal ?? (Kinds.IsEmpty ? "proptastic: Steps(…) needs at least one .Step(…) to take" : null);

    /// <summary>
    /// The step before this is taken only when <paramref name="holds"/> says the state allows it;
    /// otherwise the run skips it, its arguments still drawn, and goes on. Where the steps draw as
    /// the run goes, as they do when one draws handles or from the state, it's checked once the
    /// step is picked, and a step it skips draws no arguments, so an argument's domain can rely on
    /// it.
    /// </summary>
    /// <example>
    /// <code>
    /// var stack = Steps(() => new Stack&lt;int>())
    ///     .Step("push", Integers(), (items, item) => items.Push(item))
    ///     .Step("pop", items => items.Pop()).When(items => items.Count > 0);
    /// ForAll(stack).Check();
    /// </code>
    /// </example>
    public Steps<TState> When(Func<TState, bool> holds)
    {
        ArgumentNullException.ThrowIfNull(holds);
        if (Records)
        {
            return Refuse("a record step's precondition is the record's own: skip it in the step");
        }
        if (Kinds.IsEmpty)
        {
            return Refuse(".When(…) is the precondition of the step before it: put it after a .Step(…)");
        }
        return this with { Kinds = Kinds.SetItem(Kinds.Count - 1, Kinds[^1] with { When = holds }) };
    }

    /// <summary>
    /// Steps as records taken only when <paramref name="holds"/> says the state allows the one
    /// drawn, F#'s <c>Steps.onlyWhen (fun state step -> …)</c> after <c>Steps.each</c>; otherwise
    /// the run skips it, as it does a step <c>.When</c> skips, once it's drawn.
    /// </summary>
    internal Steps<TState> WhenEach(Func<TState, object?, bool> holds)
    {
        ArgumentNullException.ThrowIfNull(holds);
        return Records
            ? this with { Kinds = Kinds.SetItem(0, Kinds[0] with { WhenDrawn = (state, drawn) => holds(state, drawn[0]) }) }
            : Refuse("a precondition on the step drawn is for steps as values, Steps.each's: put it after Steps.each");
    }

    /// <summary>
    /// What holds at the start and after every step, whatever ran:
    /// <c>.Invariant("money is conserved", accounts =&gt; …)</c>. A failure names it, and the step
    /// after which it broke.
    /// </summary>
    /// <example>
    /// <code>
    /// var digits = Steps(() => new List&lt;int>())
    ///     .Step("add", Integers().AtLeast(0).AtMost(9), (held, digit) => held.Add(digit))
    ///     .Invariant("only digits", held => held.All(digit => digit is >= 0 and &lt;= 9));
    /// ForAll(digits).Check();
    /// </code>
    /// </example>
    public Steps<TState> Invariant(string name, Func<TState, bool> holds)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(holds);
        return this with { Invariants = Invariants.Add((name, holds)) };
    }

    /// <summary>
    /// The step named <paramref name="name"/>, its arguments drawn by
    /// <paramref name="parts"/>, taken by the body <paramref name="body"/> makes of the
    /// arguments resolved: what each of <c>.Step</c>'s arities adds.
    /// </summary>
    internal Steps<TState> Adding(StepName name, Drawer[] parts, Func<object?[], Action<TState>> body, bool records = false)
    {
        var kind = new Kind<TState>(name, Kinds.Count, parts, (state, values) => body(values)(state));
        var steps = this with { Kinds = Kinds.Add(kind), Records = records || Records };
        if (Kinds.Any(other => other.Name.Name == name.Name))
        {
            steps = steps.Refuse($"there's a step called {Escaping.Quoted(name.Name)} already: a pin names a step by its name");
        }
        return kind.Refusal is { } mistake ? steps.Refuse(mistake) : steps;
    }

    /// <summary>These steps, on the state <paramref name="model"/> gives in place of the one they were written for.</summary>
    internal Steps<TState> On(Func<TState> model) => this with { Start = model };

    /// <summary>Keeps <paramref name="mistake"/> as why the steps can't run, unless one was said before it.</summary>
    internal Steps<TState> Refuse(string mistake) => this with { refusal = refusal ?? "proptastic: " + mistake };
}
