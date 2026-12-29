using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Proptastic.Report;
using Proptastic.Running;
using Proptastic.Stateful;

namespace Proptastic;

public static partial class Properties
{
    /// <summary>
    /// A stateful test of <paramref name="steps"/>: <c>ForAll(purse).Check()</c>, with
    /// <c>.Tries</c>, <c>.Seed</c> and <c>.Example</c> as on any property.
    /// </summary>
    public static StatefulProperty<TState> ForAll<TState>(Steps<TState> steps) => new(steps);

    /// <summary>
    /// One step for <c>.Example(…)</c> on a stateful test, by its name and its arguments, each of
    /// the type the step takes: <c>Step("deposit", "alice", 1L)</c>, as a failure's
    /// <c>pin it:</c> line writes it.
    /// </summary>
    public static Step Step(string name, params object?[] arguments) => new(name, [.. arguments]);
}

/// <summary>One step pinned by its name and its arguments, made by <c>Step(…)</c>.</summary>
/// <param name="Name">The step's name.</param>
/// <param name="Arguments">Its arguments, each of the type the step takes.</param>
// Step is the vocabulary's word in every edition; that it's a keyword in Visual Basic matters
// less than one word across editions, and VB can still name it in brackets.
[SuppressMessage("Naming", "CA1716", Justification = "The vocabulary's word")]
public sealed record Step(string Name, IReadOnlyList<object?> Arguments)
{
    /// <summary>Whether it's a step as a record, pinned as itself, its one argument: <c>Steps(start, domain, take)</c>'s.</summary>
    internal bool Record { get; private init; }

    /// <summary><paramref name="value"/> pinned as a step as a record, a value of the domain <c>Steps(start, domain, take)</c> draws them from.</summary>
    internal static Step Of(object? value) => new("", [value]) { Record = true };
}

/// <summary>
/// A stateful test, from <c>ForAll(steps)</c>: <c>.Tries</c>, <c>.Seed</c> and <c>.Example</c> as
/// on any property, then <c>.Check()</c>, whose check is the invariants and the steps' own. Each
/// method returns a new property.
/// </summary>
/// <typeparam name="TState">The state the steps are taken on.</typeparam>
public sealed partial record StatefulProperty<TState>
{
    private readonly Steps<TState> steps;
    private ImmutableList<Example> examples = [];
    private Seed? seed;
    private int? tries;

    /// <summary>Why it can't run: a mistake in its steps or in a pin, the first said.</summary>
    private string? refusal;

    internal StatefulProperty(Steps<TState> steps)
    {
        this.steps = steps ?? throw new ArgumentNullException(nameof(steps));
        refusal = steps.Refused;
    }

    /// <summary>
    /// How many random tries to make: unless said, 500 for each step it can take, and at least
    /// 1,000, as a bug needs its steps in an order. <c>PROPTASTIC_TRIES</c> wins over it.
    /// </summary>
    public StatefulProperty<TState> Tries(int count) => this with { tries = count };

    /// <summary>The seed the random tries are drawn from: a new one each run unless said. <c>PROPTASTIC_SEED</c> wins over it.</summary>
    public StatefulProperty<TState> Seed(ulong value) => this with { seed = new Seed(value) };

    /// <summary>
    /// Steps to take, in order, before the random tries: each <c>Step("deposit", "alice", 1L)</c>,
    /// as a failure's <c>pin it:</c> line gives them.
    /// </summary>
    public StatefulProperty<TState> Example(params Step[] pinned)
    {
        ArgumentNullException.ThrowIfNull(pinned);
        return Pinned(pinned);
    }

    /// <summary>
    /// Steps as records to take, in order, before the random tries: each a value of the domain
    /// <c>Steps(start, domain, take)</c> draws them from, as a failure's <c>pin it:</c> line gives them.
    /// </summary>
    public StatefulProperty<TState> Example(params object?[] records)
    {
        ArgumentNullException.ThrowIfNull(records);
        return Pinned([.. records.Select(Step.Of)]);
    }

    /// <summary>
    /// Where the example before came from, <c>.Example(Step("deposit", "alice", 1L)).Via("issue
    /// 123")</c>: a failure on it says so, as on any property. <c>proptastic example</c> pins a
    /// counterexample with it.
    /// </summary>
    /// <exception cref="InvalidOperationException">No example comes before it.</exception>
    /// <example>
    /// <code>
    /// var purse = Steps(() => new long[1])
    ///     .Step("add", Integers&lt;long&gt;().AtLeast(1).AtMost(10), (total, amount) => total[0] += amount)
    ///     .Invariant("never negative", total => total[0] >= 0);
    /// ForAll(purse)
    ///     .Example(Step("add", 7L)).Via("issue 12")
    ///     .Tries(0)
    ///     .Check();
    /// </code>
    /// </example>
    public StatefulProperty<TState> Via(string text) => refusal is null ? this with { examples = Chain.Saying(examples, text) } : this;

    /// <summary>
    /// Runs the steps on <paramref name="count"/> threads at once, 1 to 8, sharing one state: each
    /// try draws some steps to take first, on one thread, then each thread's, and runs them on
    /// every schedule with at most 2 preemptions, fewest first, up to 1,000 a try. Only one thread
    /// runs at a time, and proptastic switches threads only at points it sees: before each step but
    /// a thread's first, and before each lock taken from <c>Proptastic.Sync</c>. The state is an
    /// object the code under test guards itself, shared by every thread.
    /// </summary>
    /// <example>
    /// <code>
    /// public sealed class Turnstile
    /// {
    ///     private readonly Proptastic.Sync.Lock guard = Lock("turnstile");
    ///     private int count;
    ///
    ///     public int Pass()
    ///     {
    ///         using (guard.EnterScope())
    ///         {
    ///             return ++count;
    ///         }
    ///     }
    /// }
    ///
    /// var gate = Steps(() => new Turnstile()).Step("pass", turnstile => Record(turnstile.Pass()));
    /// ForAll(gate).Threads(2).Tries(20).Check();
    /// </code>
    /// </example>
    public ThreadedProperty<TState> Threads(int count) =>
        new(steps, count, (tries, seed), Refusal ?? (everyState is null ? ThreadedProperty<TState>.Refused(steps, count, examples.Count) : NotOnThreads));

    /// <summary>
    /// Runs it now: the examples, then the random tries, each on a new state. A try fails when an
    /// invariant breaks or a step fails, and it throws a <see cref="PropertyFailedException"/> with
    /// the steps shrunk. The test's name, <paramref name="test"/>, keys the random stream; the
    /// compiler gives it, and the file and line.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public void Check([CallerMemberName] string test = "", [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        Checked(Assembly.GetCallingAssembly(), (test, file, line));
    }

    /// <summary>Runs it now, as <c>Check</c> does, for the test in <paramref name="tests"/> at <paramref name="at"/>: as another language's entry points run it.</summary>
    internal void Checked(Assembly tests, (string Test, string File, int Line) at)
    {
        if (Refusal is { } refused)
        {
            throw new ArgumentException(Dialect.Hinted(refused));
        }
        var (visiting, places) = Visiting(steps);
        new Run(Asked(tests, at, visiting) with { Places = places }).Check();
    }

    internal Asked Asked(Assembly tests, (string Test, string File, int Line) at, Steps<TState> steps)
    {
        var domain = new StepsDomain<TState>(steps);
        var asItGoes = steps.AsItGoes;
        return new(
            at.Test,
            source => [asItGoes ? new Script<TState>(source) : source.Draw(domain, Label.Draw)],
            values => Play.Of(steps, values.At<Script<TState>>(0)),
            [null],
            examples,
            seed,
            tries ?? StatefulTries.ByDefault(steps.ToPick),
            tests,
            Identity.Of(at.Test),
            (at.File, at.Line),
            domain.Shape)
        { HintsExhaustively = false };
    }

    /// <summary>These steps pinned as one more example; refused where one names no step, or gives a step what it doesn't take.</summary>
    private StatefulProperty<TState> Pinned(IReadOnlyList<Step> given) => Pinning(steps, given) switch
    {
        ({ } drawn, _) => this with { examples = examples.Add(new Example([new Script<TState>(drawn)])) },
        // Pinning says why wherever it pins no steps
        (_, var refusal) => Refused(refusal!),
    };

    /// <summary><paramref name="given"/> as the steps of <paramref name="steps"/> they pin; or why not, where one names no step, or gives a step what it doesn't take.</summary>
    internal static (List<DrawnStep<TState>>? Steps, string? Refusal) Pinning(Steps<TState> steps, IReadOnlyList<Step> given)
    {
        if (Unrecorded(steps, given) is { } refusal)
        {
            return (null, refusal);
        }
        var drawn = new List<DrawnStep<TState>>();
        foreach (var step in given.Select(named => Resolved(steps, named)))
        {
            if (steps.Kinds.FirstOrDefault(kind => step.Record ? kind.Name.Record : kind.Name.Name == step.Name) is not { } kind)
            {
                return (null, $"proptastic: there's no step called {Escaping.Quoted(step.Name)}");
            }
            if (kind.Pinned(step.Arguments) is not { } pinned)
            {
                var gives = string.Join(", ", step.Arguments.Select(argument => argument is null ? "null" : Types.Named(argument.GetType())));
                return (null, $"proptastic: step {Escaping.Quoted(kind.Name.Name)} takes {kind.Takes}, and the example gives ({gives}): write each argument as its type, such as 1L");
            }
            drawn.Add(pinned);
        }
        return (drawn, null);
    }

    /// <summary>
    /// <paramref name="step"/>, or, where it names no step of <paramref name="steps"/> and they're
    /// records, the record it names in the dialect, as F#'s <c>Step("Deposit", …)</c> names a
    /// union's case.
    /// </summary>
    private static Step Resolved(Steps<TState> steps, Step step) =>
        !step.Record && steps.RecordType is { } type && steps.Kinds.All(kind => kind.Name.Name != step.Name)
            && Dialect.Current?.Case(type, step.Name, step.Arguments) is { } record
            ? Step.Of(record)
            : step;

    /// <summary>Why <paramref name="given"/> can't pin <paramref name="steps"/>: steps as records, where they're steps by name; null where they can.</summary>
    private static string? Unrecorded(Steps<TState> steps, IReadOnlyList<Step> given)
    {
        if (steps.Records || !given.Any(step => step.Record))
        {
            return null;
        }
        var records = string.Join(", ", given.Where(step => step.Record).Select(step => Shown.Of(step.Arguments[0]).Flat));
        return $"proptastic: an example of these steps is Step(name, arguments…), such as Step(\"deposit\", \"alice\", 1L): {records}";
    }

    private StatefulProperty<TState> Refused(string reason) => this with { refusal = refusal ?? reason };
}
