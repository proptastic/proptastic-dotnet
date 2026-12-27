namespace Proptastic.FSharp

open System
open System.Collections.Generic
open System.Threading.Tasks
open Proptastic

open Proptastic.Report
open Proptastic.Running

/// <summary>
/// What a check returned, and the task of its run where it awaits: the type <c>check</c> and
/// <c>checkAsync</c> read, so a check that returns neither a <c>bool</c> nor nothing doesn't
/// compile. Only proptastic's own code uses it.
/// </summary>
[<Sealed; ComponentModel.EditorBrowsable(ComponentModel.EditorBrowsableState.Never)>]
type Checked<'Result> internal (task: Task) =
    /// <summary>The run, ended where the check didn't await.</summary>
    member _.Task = task

/// <summary>A property of one draw, made by <c>forAll</c>: <c>forAll (lists (integers ())) |> check (fun xs -> …)</c>. Each word of its chain returns a new property.</summary>
[<Sealed>]
type Property<'T> internal (inner: Proptastic.Property<'T>) =

    member internal _.Inner = inner

    member internal _.Types = [ typeof<'T> ]

    /// <summary>An input to check before any random try, as a failure's pin writes it.</summary>
    member _.Example(value: 'T) = Property<'T>(inner.Example value)

    /// <summary>Inputs to check before any random try, in order.</summary>
    member _.Examples(values: 'T seq) = Property<'T>(inner.Examples values)

    /// <summary>Where the example before came from: a failure on it says so.</summary>
    member _.Via(text: string) =
        Property<'T>(Said.inFSharp (fun () -> inner.Via text))

    /// <summary>The seed the random tries are drawn from.</summary>
    member _.Seed(value: uint64) = Property<'T>(inner.Seed value)

    /// <summary>How many random tries to make.</summary>
    member _.Tries(count: int) = Property<'T>(inner.Tries count)

    /// <summary>The key of the property's corpus, in place of its test's class and name.</summary>
    member _.Id(name: string) = Property<'T>(inner.Id name)

    /// <summary>Every value the draws can take, once each, in place of random tries.</summary>
    member _.Exhaustively() = Property<'T>(inner.Exhaustively())

    /// <summary>A health check that's fine for this property, and why.</summary>
    member _.Allow(check: string, why: string) =
        Property<'T>(Said.inFSharp (fun () -> inner.Allow(check, why)))

    /// <summary>
    /// Runs it now: a check that asserts, returning nothing, or one that returns whether it
    /// holds, false failing the try. What it returns says which, so a <c>bool</c> is never dropped.
    /// </summary>
    member this.Check(check: 'T -> 'Result) : Checked<'Result> =
        Running.run
            inner.Chained
            this.Types
            check
            (Running.body<'Result>(fun values -> check (Running.value<'T> values 0)))

        Checked<'Result>(Task.CompletedTask)

    /// <summary>Runs it now, a check that awaits: a task, a <c>task { }</c> or an <c>async { }</c>, each try's run to its end.</summary>
    member this.CheckAsync(check: 'T -> 'Result) : Checked<'Result> =
        Checked<'Result>(
            Running.runAsync
                inner.Chained
                this.Types
                check
                (Running.awaiting<'Result>(fun values -> box (check (Running.value<'T> values 0))))
        )

    /// <summary>An outcome of the model it follows that its draws can't reach, and why: printed, and a failure if it comes up.</summary>
    member _.Unreachable(outcome: string, reason: string) =
        Property<'T>(inner.Unreachable(outcome, reason))

    /// <summary>
    /// Runs it now against a model: each try's answer, what <c>answer</c> gives,
    /// must be the model's, and every outcome the model names must come up.
    /// </summary>
    member this.Follows((model: Model, answer: 'T -> 'Answer)) =
        Running.follow inner.Chained this.Types answer (fun asked ->
            inner.Followed(asked, model, fun values -> box (answer (Running.value<'T> values 0))))

    /// <summary>Runs it now as the laws of equality over three values it draws.</summary>
    member _.CheckEquals() =
        let tests, at = Running.tests ()
        use _ = Dialect.Spoken(FSharpDialect [ typeof<'T>; typeof<'T>; typeof<'T> ])
        inner.Laws("CheckEquals()", Action<'T, 'T, 'T>(fun a b c -> EqualityLaws.Check(a, b, c)), tests, at)

    /// <summary>Runs it now as the laws of the values' own order, F#'s <c>compare</c>, over three values it draws.</summary>
    member _.CheckOrdering() =
        let tests, at = Running.tests ()
        use _ = Dialect.Spoken(FSharpDialect [ typeof<'T>; typeof<'T>; typeof<'T> ])
        inner.Ordered("CheckOrdering()", Comparer<'T>.Default, tests, at)

    /// <summary>Runs it now as the laws of <paramref name="comparer"/>'s order over three values it draws.</summary>
    member _.CheckOrdering(comparer: 'T -> 'T -> int) =
        let tests, at = Running.tests ()
        use _ = Dialect.Spoken(FSharpDialect [ typeof<'T>; typeof<'T>; typeof<'T> ])
        inner.Ordered("CheckOrdering(…)", ComparisonIdentity.FromFunction comparer, tests, at)
