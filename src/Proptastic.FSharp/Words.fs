namespace Proptastic.FSharp

open System
open System.Collections.Generic
open System.Reflection
open System.Threading.Tasks
open Microsoft.FSharp.Linq.RuntimeHelpers
open Microsoft.FSharp.Quotations
open Microsoft.FSharp.Reflection
open Proptastic
open Proptastic.FSharp

/// <summary>
/// One end of a size or a length, inclusive or not, as <c>Domain.ofSize</c> and
/// <c>Domain.ofLength</c> take it, alone or in a pair: <c>Domain.ofSize (AtLeast 1, AtMost 50)</c>.
/// </summary>
type Size =
    /// <summary>At least this many.</summary>
    | AtLeast of int
    /// <summary>At most this many.</summary>
    | AtMost of int
    /// <summary>More than this many.</summary>
    | GreaterThan of int
    /// <summary>Fewer than this many.</summary>
    | LessThan of int

    member internal this.Bound =
        match this with
        | AtLeast count -> Properties.AtLeast count
        | AtMost count -> Properties.AtMost count
        | GreaterThan count -> Properties.GreaterThan count
        | LessThan count -> Properties.LessThan count

/// The forms <c>forAll</c> takes, found by the type of what it's given: one domain, a tuple of
/// two to six, or steps. Only proptastic's own code calls it.
type ForAll =
    static member Of(domain: Domain<'T>, _: ForAll) = Property<'T>(Properties.ForAll domain)

    static member Of((first: #Domain<'T1>, second: #Domain<'T2>), _: ForAll) =
        Property<'T1, 'T2>(Properties.ForAll(first :> Domain<'T1>, second :> Domain<'T2>))

    static member Of((first: #Domain<'T1>, second: #Domain<'T2>, third: #Domain<'T3>), _: ForAll) =
        Property<'T1, 'T2, 'T3>(Properties.ForAll(first :> Domain<'T1>, second :> Domain<'T2>, third :> Domain<'T3>))

    static member Of
        ((first: #Domain<'T1>, second: #Domain<'T2>, third: #Domain<'T3>, fourth: #Domain<'T4>), _: ForAll)
        =
        Property<'T1, 'T2, 'T3, 'T4>(
            Properties.ForAll(first :> Domain<'T1>, second :> Domain<'T2>, third :> Domain<'T3>, fourth :> Domain<'T4>)
        )

    static member Of
        (
            (first: #Domain<'T1>, second: #Domain<'T2>, third: #Domain<'T3>, fourth: #Domain<'T4>, fifth: #Domain<'T5>),
            _: ForAll
        ) =
        Property<'T1, 'T2, 'T3, 'T4, 'T5>(
            Properties.ForAll(
                first :> Domain<'T1>,
                second :> Domain<'T2>,
                third :> Domain<'T3>,
                fourth :> Domain<'T4>,
                fifth :> Domain<'T5>
            )
        )

    static member Of
        (
            (first: #Domain<'T1>,
             second: #Domain<'T2>,
             third: #Domain<'T3>,
             fourth: #Domain<'T4>,
             fifth: #Domain<'T5>,
             sixth: #Domain<'T6>),
            _: ForAll
        ) =
        Property<'T1, 'T2, 'T3, 'T4, 'T5, 'T6>(
            Properties.ForAll(
                first :> Domain<'T1>,
                second :> Domain<'T2>,
                third :> Domain<'T3>,
                fourth :> Domain<'T4>,
                fifth :> Domain<'T5>,
                sixth :> Domain<'T6>
            )
        )

    static member Of(steps: Steps<'State>, _: ForAll) =
        StatefulProperty<'State>(Properties.ForAll steps)

    static member Of(built: BuiltSteps<'State>, _: ForAll) =
        StatefulProperty<'State>(Properties.ForAll built)

/// <summary>
/// The forms <c>Steps.step</c> takes, found by its arguments: none, one, or a tuple of up to
/// four. Only proptastic's own code calls it.
/// </summary>
[<ComponentModel.EditorBrowsable(ComponentModel.EditorBrowsableState.Never)>]
type StepOf =
    static member Of((), take: 'State -> unit, steps: Steps<'State>, name: string, _: StepOf) =
        steps.Step(name, Action<'State>(take))

    static member Of(first: Argument<'A>, take: 'State -> 'A -> unit, steps: Steps<'State>, name: string, _: StepOf) =
        steps.Step(name, first, Action<'State, 'A>(take))

    static member Of
        (
            (first: #Argument<'A>, second: #Argument<'B>),
            take: 'State -> 'A -> 'B -> unit,
            steps: Steps<'State>,
            name: string,
            _: StepOf
        ) =
        steps.Step(name, first, second, Action<'State, 'A, 'B>(take))

    static member Of
        (
            (first: #Argument<'A>, second: #Argument<'B>, third: #Argument<'C>),
            take: 'State -> 'A -> 'B -> 'C -> unit,
            steps: Steps<'State>,
            name: string,
            _: StepOf
        ) =
        steps.Step(name, first, second, third, Action<'State, 'A, 'B, 'C>(take))

    static member Of
        (
            (first: #Argument<'A>, second: #Argument<'B>, third: #Argument<'C>, fourth: #Argument<'D>),
            take: 'State -> 'A -> 'B -> 'C -> 'D -> unit,
            steps: Steps<'State>,
            name: string,
            _: StepOf
        ) =
        steps.Step(name, first, second, third, fourth, Action<'State, 'A, 'B, 'C, 'D>(take))

/// <summary>
/// The forms <c>Steps.onlyWhen</c> takes, found by its precondition: on the state, for the step
/// before it, or on the state and the step drawn, for <c>Steps.each</c>'s. Only proptastic's own
/// code calls it.
/// </summary>
[<ComponentModel.EditorBrowsable(ComponentModel.EditorBrowsableState.Never)>]
type OnlyWhenOf =
    static member When(holds: 'State -> bool, steps: Steps<'State>, _: OnlyWhenOf) =
        if steps.Records then
            steps.Refuse
                "a precondition of steps as values is on the step drawn too: Steps.onlyWhen (fun state step -> …)"
        else
            steps.When(Func<'State, bool>(holds))

    static member When(holds: 'State -> 'Step -> bool, steps: Steps<'State>, _: OnlyWhenOf) =
        steps.WhenEach(Func<'State, obj, bool>(fun state drawn -> holds state (unbox<'Step> drawn)))

/// <summary>
/// Steps that await, added by <c>Steps.stepAsync</c>, and what their step returns: a task, a
/// <c>task { }</c> or an <c>async { }</c>, which <c>Steps.stepAsync</c> reads, so a step that
/// returns anything else doesn't compile. Only proptastic's own code uses it.
/// </summary>
[<Sealed; ComponentModel.EditorBrowsable(ComponentModel.EditorBrowsableState.Never)>]
type Awaiting<'Result, 'State> internal (steps: Steps<'State>) =
    /// <summary>The steps, the one that awaits added.</summary>
    member _.Steps = steps

/// <summary>What a step that awaits returns, as a task: its own, or its <c>async</c> started on this thread.</summary>
module internal Awaited =
    let task (returned: obj) : Task =
        match returned with
        | :? Task as running -> running
        | :? Async<unit> as running -> Async.StartImmediateAsTask running :> Task
        | _ -> invalidOp "proptastic: a step that awaits returns a task, a task { } or an async { }"

/// <summary>
/// The forms <c>Steps.stepAsync</c> takes, found by its arguments, as <c>Steps.step</c>'s are.
/// Only proptastic's own code calls it.
/// </summary>
[<ComponentModel.EditorBrowsable(ComponentModel.EditorBrowsableState.Never)>]
type StepAsyncOf =
    static member Of((), take: 'State -> 'R, steps: Steps<'State>, name: string, _: StepAsyncOf) =
        Awaiting<'R, 'State>(steps.StepAsync(name, Func<'State, Task>(fun state -> Awaited.task (box (take state)))))

    static member Of
        (first: Argument<'A>, take: 'State -> 'A -> 'R, steps: Steps<'State>, name: string, _: StepAsyncOf)
        =
        Awaiting<'R, 'State>(
            steps.StepAsync(name, first, Func<'State, 'A, Task>(fun state a -> Awaited.task (box (take state a))))
        )

    static member Of
        (
            (first: #Argument<'A>, second: #Argument<'B>),
            take: 'State -> 'A -> 'B -> 'R,
            steps: Steps<'State>,
            name: string,
            _: StepAsyncOf
        ) =
        Awaiting<'R, 'State>(
            steps.StepAsync(
                name,
                first,
                second,
                Func<'State, 'A, 'B, Task>(fun state a b -> Awaited.task (box (take state a b)))
            )
        )

    static member Of
        (
            (first: #Argument<'A>, second: #Argument<'B>, third: #Argument<'C>),
            take: 'State -> 'A -> 'B -> 'C -> 'R,
            steps: Steps<'State>,
            name: string,
            _: StepAsyncOf
        ) =
        Awaiting<'R, 'State>(
            steps.StepAsync(
                name,
                first,
                second,
                third,
                Func<'State, 'A, 'B, 'C, Task>(fun state a b c -> Awaited.task (box (take state a b c)))
            )
        )

    static member Of
        (
            (first: #Argument<'A>, second: #Argument<'B>, third: #Argument<'C>, fourth: #Argument<'D>),
            take: 'State -> 'A -> 'B -> 'C -> 'D -> 'R,
            steps: Steps<'State>,
            name: string,
            _: StepAsyncOf
        ) =
        Awaiting<'R, 'State>(
            steps.StepAsync(
                name,
                first,
                second,
                third,
                fourth,
                Func<'State, 'A, 'B, 'C, 'D, Task>(fun state a b c d -> Awaited.task (box (take state a b c d)))
            )
        )

/// <summary>
/// What a step that awaits may return, named for the compiler's message where it returns
/// something else: a task, a <c>task { }</c> or an <c>async { }</c>. Only proptastic's own code calls it.
/// </summary>
[<ComponentModel.EditorBrowsable(ComponentModel.EditorBrowsableState.Never)>]
type AStepAwaits =
    static member TaskOrAsync(awaiting: Awaiting<Task, 'State>, _: AStepAwaits) = awaiting.Steps
    static member TaskOrAsync(awaiting: Awaiting<Task<unit>, 'State>, _: AStepAwaits) = awaiting.Steps
    static member TaskOrAsync(awaiting: Awaiting<Async<unit>, 'State>, _: AStepAwaits) = awaiting.Steps

/// <summary>
/// The forms <c>recursive</c> takes, found by its rule: a leaf and what holds the inner values,
/// <c>recursive leaf (fun inner -> …)</c>, or what the first is told and the rule that makes a
/// value from what it's told, <c>recursive start (fun told inner -> …)</c>. Only proptastic's own
/// code calls it.
/// </summary>
[<ComponentModel.EditorBrowsable(ComponentModel.EditorBrowsableState.Never)>]
type RecursiveOf =
    static member Of(leaf: Domain<'T>, inner: Domain<'T> -> Domain<'T>, _: RecursiveOf) =
        Properties.Recursive(leaf, Func<Domain<'T>, Domain<'T>>(inner))

    static member Of(start: 'Told, rule: 'Told -> ('Told -> Domain<'T>) -> Domain<'T>, _: RecursiveOf) =
        Properties.Recursive<'Told, 'T>(
            start,
            Func<'Told, Func<'Told, Domain<'T>>, Domain<'T>>(fun told inner -> rule told inner.Invoke)
        )

/// <summary>
/// The forms <c>Domain.excluding</c> takes, found by what it's given and the domain: values, as
/// any domain takes them, keeping integers and dates the domains they were; or, for dates,
/// days of the week, or what says a date is left out. Only proptastic's own code calls it.
/// </summary>
[<ComponentModel.EditorBrowsable(ComponentModel.EditorBrowsableState.Never)>]
type ExcludingOf =
    static member Of(values: 'T list, domain: Domain<'T>, _: ExcludingOf) = domain.Excluding(Array.ofList values)

    static member Of(values: 'T list, domain: Integers<'T>, _: ExcludingOf) = domain.Excluding(Array.ofList values)

    static member Of(weekdays: DayOfWeek list, domain: Dates, _: ExcludingOf) = domain.Excluding(Array.ofList weekdays)

#if NETSTANDARD2_1
    static member Of(values: DateTime list, domain: Dates, _: ExcludingOf) =
        domain.Excluding(values = Array.ofList values)

    static member Of(leftOut: DateTime -> bool, domain: Dates, _: ExcludingOf) =
        domain.Excluding(Func<DateTime, bool>(leftOut))
#else
    static member Of(values: DateOnly list, domain: Dates, _: ExcludingOf) =
        domain.Excluding(values = Array.ofList values)

    static member Of(leftOut: DateOnly -> bool, domain: Dates, _: ExcludingOf) =
        domain.Excluding(Func<DateOnly, bool>(leftOut))
#endif

/// <summary>
/// The forms the internet's words and <c>paths</c> take, found by their argument: nothing,
/// <c>emails ()</c>, or what C# gives the same word, <c>emails (domains ())</c>,
/// <c>paths PathProfile.Posix</c>. Only proptastic's own code calls it.
/// </summary>
[<ComponentModel.EditorBrowsable(ComponentModel.EditorBrowsableState.Never)>]
type GivenOf =
    static member Domains((), _: GivenOf) = Internet.Domains()
    static member Domains(topLevel: Domain<string>, _: GivenOf) = Internet.Domains topLevel
    static member Emails((), _: GivenOf) = Internet.Emails()
    static member Emails(hosts: Domain<string>, _: GivenOf) = Internet.Emails hosts
    static member Urls((), _: GivenOf) = Internet.Urls()
    static member Urls(hosts: Domain<string>, _: GivenOf) = Internet.Urls hosts
    static member Paths((), _: GivenOf) = Properties.Paths()
    static member Paths(profile: PathProfile, _: GivenOf) = Properties.Paths profile

/// <summary>
/// The forms <c>lean</c> takes, found by its argument: a model's name, <c>lean "Counter"</c>, or a
/// project at a path and its executable, <c>lean ("models/lean", "counter")</c>. Only
/// proptastic's own code calls it.
/// </summary>
[<ComponentModel.EditorBrowsable(ComponentModel.EditorBrowsableState.Never)>]
type LeanOf =
    static member Of(name: string, _: LeanOf) = Properties.Lean name

    static member Of((project: string, executable: string), _: LeanOf) = Properties.Lean(project, executable)

/// <summary>
/// The forms <c>spec</c> takes its name in, found by its type: a name, <c>spec "Reserve" …</c>,
/// whose graph is models/tla/Reserve.dot, or a name and a graph at a path of its own,
/// <c>spec ("Reserve", "specs/Reserve.dot") …</c>. Only proptastic's own code calls it.
/// </summary>
[<ComponentModel.EditorBrowsable(ComponentModel.EditorBrowsableState.Never)>]
type SpecOf =
    static member Of(name: string, _: SpecOf) = struct (name, (null: string))

    static member Of((name: string, graph: string), _: SpecOf) = struct (name, graph)

/// <summary>
/// What a check may return, named for the compiler's message where it returns something else:
/// a <c>bool</c>, false failing the try, or nothing. Only proptastic's own code calls it.
/// </summary>
[<ComponentModel.EditorBrowsable(ComponentModel.EditorBrowsableState.Never)>]
type ACheckReturns =
    static member BoolOrUnit(_: Checked<bool>, _: ACheckReturns) = ()
    static member BoolOrUnit(_: Checked<unit>, _: ACheckReturns) = ()
    static member BoolOrUnit(_: unit, _: ACheckReturns) = ()

/// <summary>
/// What a check that awaits may return, named for the compiler's message where it returns
/// something else: a task, a <c>task { }</c> or an <c>async { }</c>. Only proptastic's own code calls it.
/// </summary>
[<ComponentModel.EditorBrowsable(ComponentModel.EditorBrowsableState.Never)>]
type ACheckAwaits =
    static member TaskOrAsync(outcome: Checked<Task>, _: ACheckAwaits) = outcome.Task
    static member TaskOrAsync(outcome: Checked<Task<unit>>, _: ACheckAwaits) = outcome.Task
    static member TaskOrAsync(outcome: Checked<Async<unit>>, _: ACheckAwaits) = outcome.Task

/// <summary>
/// The <c>domain { }</c> computation expression: <c>let!</c> draws as <c>Domain.flatMap</c> does,
/// and <c>let! … and! …</c> as C#'s <c>Domain(a, b, make)</c>, each part in a field's span.
/// </summary>
[<Sealed>]
type DomainBuilder internal () =
    member _.Bind(domain: Domain<'T>, pick: 'T -> Domain<'U>) : Domain<'U> =
        domain.FlatMap(Func<'T, Domain<'U>>(pick))

    member _.BindReturn(domain: Domain<'T>, make: 'T -> 'U) : Domain<'U> = domain.Map(Func<'T, 'U>(make))

    member _.Return(value: 'T) : Domain<'T> = Properties.Domain<'T>(fun _ -> value)

    member _.ReturnFrom(domain: Domain<'T>) : Domain<'T> = domain

    member _.MergeSources(first: Domain<'T1>, second: Domain<'T2>) : Domain<'T1 * 'T2> =
        Properties.Domain(first, second, fun one two -> (one, two))

    member _.MergeSources3(first: Domain<'T1>, second: Domain<'T2>, third: Domain<'T3>) : Domain<'T1 * 'T2 * 'T3> =
        Properties.Domain(first, second, third, fun one two three -> (one, two, three))

    member _.MergeSources4
        (first: Domain<'T1>, second: Domain<'T2>, third: Domain<'T3>, fourth: Domain<'T4>)
        : Domain<'T1 * 'T2 * 'T3 * 'T4> =
        Properties.Domain(first, second, third, fourth, fun one two three four -> (one, two, three, four))

    member _.MergeSources5
        (first: Domain<'T1>, second: Domain<'T2>, third: Domain<'T3>, fourth: Domain<'T4>, fifth: Domain<'T5>)
        : Domain<'T1 * 'T2 * 'T3 * 'T4 * 'T5> =
        Properties.Domain(
            first,
            second,
            third,
            fourth,
            fifth,
            // The computation expression's and!: F# calls MergeSources5 with five sources, as many as are joined.
            // fsharplint:disable-next-line MaxNumberOfItemsInTuple
            fun one two three four five -> (one, two, three, four, five)
        )

    member _.MergeSources6
        (
            first: Domain<'T1>,
            second: Domain<'T2>,
            third: Domain<'T3>,
            fourth: Domain<'T4>,
            fifth: Domain<'T5>,
            sixth: Domain<'T6>
        ) : Domain<'T1 * 'T2 * 'T3 * 'T4 * 'T5 * 'T6> =
        Properties.Domain(
            first,
            second,
            third,
            fourth,
            fifth,
            sixth,
            // The computation expression's and!: F# calls MergeSources6 with six sources, as many as are joined.
            // fsharplint:disable-next-line MaxNumberOfItemsInTuple
            fun one two three four five six -> (one, two, three, four, five, six)
        )

/// The words a property is made, run and outcome with: <c>open Proptastic.FSharp</c> brings
/// them. What refines a domain is in <see cref="Domain"/>, and what builds steps in <see cref="Steps"/>.
[<AutoOpen>]
module Words =

    /// <summary>What <c>check</c> calls, so a check that returns neither a bool nor nothing doesn't compile: only proptastic's own code calls it.</summary>
    [<ComponentModel.EditorBrowsable(ComponentModel.EditorBrowsableState.Never)>]
    let inline checkReturns (witness: ^W) (outcome: ^R) =
        ((^W or ^R): (static member BoolOrUnit: ^R * ^W -> unit) (outcome, witness))

    /// <summary>What <c>checkAsync</c> calls, so a check that returns no task or async doesn't compile: only proptastic's own code calls it.</summary>
    [<ComponentModel.EditorBrowsable(ComponentModel.EditorBrowsableState.Never)>]
    let inline checkAwaits (witness: ^W) (outcome: ^R) =
        ((^W or ^R): (static member TaskOrAsync: ^R * ^W -> Task) (outcome, witness))

    /// <summary>What <c>forAll</c> calls, finding its form by the type of what it's given: only proptastic's own code calls it.</summary>
    [<ComponentModel.EditorBrowsable(ComponentModel.EditorBrowsableState.Never)>]
    // Unannotated, as a return type said would have F# settle the overload where it's defined.
    let inline forAllOf (witness: ^W) (domains: ^D) =
        ((^W or ^D): (static member Of: ^D * ^W -> ^P) (domains, witness))

    /// <summary>
    /// A property of one draw from each domain, <c>forAll (lists (integers ()))</c>, or of a
    /// tuple of up to six, <c>forAll (lists (integers ()), integers ())</c>; or of steps.
    /// </summary>
    /// <example><code lang="fsharp">
    /// forAll (lists (integers ()))
    /// |> check (fun xs -> List.length (List.rev xs) = List.length xs)
    /// </code></example>
    let inline forAll domains =
        forAllOf Unchecked.defaultof<ForAll> domains

    /// <summary>
    /// Runs the property now: <c>check (fun xs -> …)</c> with a check that asserts, or one that
    /// returns whether it holds, false failing the try; <c>check ()</c> for steps.
    /// </summary>
    /// <example><code lang="fsharp">
    /// forAll (strings ())
    /// |> check (fun text -> (text + text).Length = 2 * text.Length)
    /// </code></example>
    let inline check (check: ^F) (property: ^P) =
        checkReturns Unchecked.defaultof<ACheckReturns> ((^P: (member Check: ^F -> ^R) (property, check)))

    /// <summary>Runs the property now with a check that awaits, a <c>task { }</c> or an <c>async { }</c>: the task it returns ends with the run.</summary>
    let inline checkAsync (check: ^F) (property: ^P) =
        checkAwaits Unchecked.defaultof<ACheckAwaits> ((^P: (member CheckAsync: ^F -> ^R) (property, check)))

    /// <summary>Runs the property now as the laws of equality: reflexive, symmetric, transitive, and equal values' hash codes equal.</summary>
    let checkEquals (property: Property<'T>) = property.CheckEquals()

    /// <summary>Runs the property now as the laws of the values' own order, <c>compare</c>'s.</summary>
    let checkOrdering (property: Property<'T>) = property.CheckOrdering()

    /// <summary>Runs the property now as the laws of <paramref name="comparer"/>'s order.</summary>
    let checkOrderingBy (comparer: 'T -> 'T -> int) (property: Property<'T>) = property.CheckOrdering comparer

    /// <summary>An input to check before any random try, as a failure's pin writes it: <c>example [0; 0]</c>; a tuple for several draws; a list of steps for steps.</summary>
    let inline example (value: ^V) (property: ^P) : ^P =
        (^P: (member Example: ^V -> ^P) (property, value))

    /// <summary>Inputs to check before any random try, in order.</summary>
    let inline examples (values: ^V) (property: ^P) : ^P =
        (^P: (member Examples: ^V -> ^P) (property, values))

    /// <summary>Where the example before came from: <c>example "a\tb" |> via "issue 123"</c>.</summary>
    let inline via (text: string) (property: ^P) : ^P =
        (^P: (member Via: string -> ^P) (property, text))

    /// <summary>The seed the random tries are drawn from: <c>seed 0x5eedUL</c>. <c>PROPTASTIC_SEED</c> wins over it.</summary>
    let inline seed (value: uint64) (property: ^P) : ^P =
        (^P: (member Seed: uint64 -> ^P) (property, value))

    /// <summary>How many random tries to make: 100 unless said. <c>PROPTASTIC_TRIES</c> wins over it.</summary>
    let inline tries (count: int) (property: ^P) : ^P =
        (^P: (member Tries: int -> ^P) (property, count))

    /// <summary>The key of the property's corpus, in place of its test's name: the vocabulary's <c>id</c>, which would hide F#'s own.</summary>
    let inline withId (name: string) (property: ^P) : ^P =
        (^P: (member Id: string -> ^P) (property, name))

    /// <summary>Every value the draws can take, once each, in place of random tries.</summary>
    let inline exhaustively (property: ^P) : ^P =
        (^P: (member Exhaustively: unit -> ^P) property)

    /// <summary>A health check that's fine for this property, and why: <c>allow "filter" "most strings aren't dates"</c>.</summary>
    let inline allow (check: string) (why: string) (property: ^P) : ^P =
        (^P: (member Allow: string * string -> ^P) (property, check, why))

    /// <summary>
    /// An outcome of the model the property follows that its draws can't reach, and why:
    /// <c>unreachable "breach" "these orders are all far below the limit"</c>. A pass prints the
    /// reason, and fails if the outcome comes up.
    /// </summary>
    let inline unreachable (outcome: string) (reason: string) (property: ^P) : ^P =
        (^P: (member Unreachable: string * string -> ^P) (property, outcome, reason))

    /// <summary>
    /// Runs the property now against a model: a model and what the code answers for each try,
    /// <c>follows (lean "Counter", Ops.counts)</c>. Each try's answer must be the model's, and
    /// every outcome the model names must come up, or be said <c>unreachable</c>.
    /// </summary>
    /// <example><code lang="fsharp">
    /// forAll (lists (any&lt;Op&gt; ()))
    /// |> follows (lean "Counter", Ops.counts)
    /// </code></example>
    let inline follows (model: ^M) (property: ^P) : unit =
        (^P: (member Follows: ^M -> unit) (property, model))

    /// <summary>What <c>lean</c> calls, finding its form: only proptastic's own code calls it.</summary>
    [<ComponentModel.EditorBrowsable(ComponentModel.EditorBrowsableState.Never)>]
    let inline leanOf (witness: ^W) (given: ^A) =
        ((^W or ^A): (static member Of: ^A * ^W -> Model) (given, witness))

    /// <summary>
    /// A model Lean's Lake built: by its name, <c>lean "Counter"</c>, the program Lake built in
    /// models/lean; or a project at a path and its executable, <c>lean ("models/lean", "counter")</c>.
    /// </summary>
    let inline lean given =
        leanOf Unchecked.defaultof<LeanOf> given

    /// <summary>What <c>spec</c> calls, finding its form: only proptastic's own code calls it.</summary>
    [<ComponentModel.EditorBrowsable(ComponentModel.EditorBrowsableState.Never)>]
    let inline specOf (witness: ^W) (given: ^A) =
        ((^W or ^A): (static member Of: ^A * ^W -> struct (string * string)) (given, witness))

    /// <summary>
    /// A TLA+ spec a stateful test follows, <c>|> follows (spec "Counter" variables within)</c>:
    /// by its name, the graph TLC dumped in models/tla, or with none, each step judged by TLC; or
    /// a name and a graph at a path, <c>spec ("Reserve", "specs/Reserve.dot") …</c>.
    /// <paramref name="variables"/> gives the spec's variables from the state, as a record,
    /// <c>fun counter -> {| i = counter.Get() |}</c>, and <paramref name="within"/> says whether
    /// the state is within the config's constants.
    /// </summary>
    let inline spec given (variables: 'State -> 'Variables) (within: 'State -> bool) : Spec<'State> =
        let struct (name, graph) = specOf Unchecked.defaultof<SpecOf> given
        Properties.Spec(name, Func<'State, 'Variables>(variables), Func<'State, bool>(within), graph)

    /// <summary>A model in any language: an executable that speaks the model protocol, and its arguments, <c>command "python3" [ "model.py" ]</c>.</summary>
    let command (executable: string) (arguments: string list) : Model =
        Properties.Command(executable, Array.ofList arguments)

    /// <summary>The steps run on <paramref name="count"/> threads at once, sharing one state, every schedule within the bound: <c>forAll steps |> threads 2 |> check ()</c>.</summary>
    let inline threads (count: int) (property: ^P) =
        (^P: (member Threads: int -> ^T) (property, count))

    /// <summary>Inside a check: skips the try unless <paramref name="condition"/> holds.</summary>
    let assume (condition: bool) = Properties.Assume condition

    /// <summary>Inside a check: counts the try under <paramref name="label"/> when <paramref name="condition"/> holds.</summary>
    let classify (condition: bool) (label: string) = Properties.Classify(condition, label)

    /// <summary>Inside a check: fails the property unless <paramref name="condition"/> holds on at least <paramref name="percent"/> of tries.</summary>
    let require (percent: float) (condition: bool) (label: string) =
        Properties.Require(percent, condition, label)

    /// <summary>Inside a check: a score the search climbs, under <paramref name="label"/>, "" for none.</summary>
    let target (score: float) (label: string) = Properties.Target(score, label)

    /// <summary>The <c>domain { }</c> computation expression.</summary>
    let domain = DomainBuilder()

    /// <summary>Booleans: <c>false</c>, then <c>true</c>.</summary>
    let booleans () = Properties.Booleans()

    /// <summary>Whole numbers of 32 bits: <c>integers () |> Domain.atLeast 0</c>.</summary>
    let integers () = Properties.Integers()

    /// <summary>Whole numbers of another width: <c>integersOf&lt;int64&gt; ()</c>.</summary>
#if NETSTANDARD2_1
    let integersOf<'T when 'T: struct and 'T: (new: unit -> 'T) and 'T :> ValueType> () = Properties.Integers<'T>()
#else
    let integersOf<'T when 'T :> Numerics.IBinaryInteger<'T> and 'T :> Numerics.IMinMaxValue<'T>> () =
        Properties.Integers<'T>()
#endif

    /// <summary>Floats of 64 bits, F#'s <c>float</c>.</summary>
    let doubles () = Properties.Doubles()

    /// <summary>Floats of 32 bits, F#'s <c>float32</c>.</summary>
    let floats () = Properties.Floats()

    /// <summary>Decimals.</summary>
    let decimals () = Properties.Decimals()

    /// <summary>Whole numbers of any size, F#'s <c>bigint</c>.</summary>
    let bigIntegers () = Properties.BigIntegers()

    /// <summary>Strings of any characters.</summary>
    let strings () = Properties.Strings()

    /// <summary>Byte arrays.</summary>
    let bytes () = Properties.Bytes()

    /// <summary>F# lists of values from <paramref name="elements"/>.</summary>
    let lists (elements: Domain<'T>) : Domain<'T list> =
        Converted<List<'T>, 'T list>(Properties.Lists elements, fun drawn -> List.ofSeq drawn)

    /// <summary>F# sets of values from <paramref name="elements"/>.</summary>
    let sets (elements: Domain<'T>) : Domain<Set<'T>> =
        Converted<HashSet<'T>, Set<'T>>(Properties.Sets elements, fun drawn -> Set.ofSeq drawn)

    /// <summary>F# maps of keys from <paramref name="keys"/> to values from <paramref name="values"/>.</summary>
    let maps (keys: Domain<'K>) (values: Domain<'V>) : Domain<Map<'K, 'V>> =
        Converted<Dictionary<'K, 'V>, Map<'K, 'V>>(
            Properties.Maps(keys, values),
            fun drawn -> drawn |> Seq.map (fun entry -> entry.Key, entry.Value) |> Map.ofSeq
        )

    /// <summary>F# options: <c>Some</c> of a value from <paramref name="values"/>, or <c>None</c>.</summary>
    let optionals (values: Domain<'T>) : Domain<'T option> =
        Optionals<'T, 'T option>(values, Some, None)

    /// <summary>One of <paramref name="values"/>, the first the simplest.</summary>
    let elements (values: 'T list) : Domain<'T> =
        Properties.Elements(Array.ofList values)

    /// <summary>A value from one of <paramref name="domains"/>, the first the simplest.</summary>
    let oneOf (domains: Domain<'T> list) : Domain<'T> = Properties.OneOf(Array.ofList domains)

    /// <summary>A domain picked <paramref name="weight"/> times as often by <c>oneOf</c>.</summary>
    let weighted (weight: int) (domain: Domain<'T>) : Domain<'T> = Properties.Weighted(weight, domain)

    /// <summary>A value that holds smaller ones: <paramref name="leaf"/>, or what <paramref name="inner"/> makes of the domain itself.</summary>
    /// <summary>What <c>recursive</c> calls, finding its form: only proptastic's own code calls it.</summary>
    [<ComponentModel.EditorBrowsable(ComponentModel.EditorBrowsableState.Never)>]
    // The form is found by what comes first alone: a rule in the support would have F# settle it
    // before it reads a lambda, so `recursive leaf (fun inner -> …)` wouldn't compile.
    let inline recursiveOf (witness: ^W) (first: ^A) (rule: ^F) =
        ((^W or ^A): (static member Of: ^A * ^F * ^W -> ^D) (first, rule, witness))

    /// <summary>
    /// Values that hold others like them: <c>recursive leaf (fun inner -> …)</c>, a leaf or what
    /// holds the values <c>inner</c> draws; or <c>recursive start (fun told inner -> …)</c>, where
    /// each value is told what it may be and draws the values it holds by <c>inner</c> with what
    /// they're told.
    /// </summary>
    let inline recursive first rule =
        recursiveOf Unchecked.defaultof<RecursiveOf> first rule

    /// <summary>Values of <typeparamref name="T"/>, found from the type: records, unions, tuples, lists, options, sets and maps by F#'s forms, the rest as C#'s <c>Any</c> finds them.</summary>
    let any<'T> () : Domain<'T> = Anys.make<'T> Given.None

    /// <summary>Dates.</summary>
    let dates () = Properties.Dates()

    /// <summary>Times of day.</summary>
    let times () = Properties.Times()

    /// <summary>Dates and times.</summary>
    let dateTimes () = Properties.DateTimes()

    /// <summary>Instants, with an offset of zero.</summary>
    let instants () = Properties.Instants()

    /// <summary>Durations.</summary>
    let durations () = Properties.Durations()

    /// <summary>Offsets from UTC.</summary>
    let offsets () = Properties.Offsets()

    /// <summary>UUIDs, F#'s <c>Guid</c>.</summary>
    let uuids () = Properties.Uuids()

    /// <summary>Numbers written as text.</summary>
    let numerals () = Properties.Numerals()

    /// <summary>What <c>paths</c> calls: only proptastic's own code calls it.</summary>
    [<ComponentModel.EditorBrowsable(ComponentModel.EditorBrowsableState.Never)>]
    let inline pathsOf (witness: ^W) (given: ^A) =
        ((^W or ^A): (static member Paths: ^A * ^W -> Paths) (given, witness))

    /// <summary>Paths: <c>paths ()</c>, portable ones, or under a profile, <c>paths PathProfile.Posix</c>.</summary>
    let inline paths given =
        pathsOf Unchecked.defaultof<GivenOf> given

    /// <summary>Numbers that pass the Luhn check.</summary>
    let luhnNumbers () = Properties.LuhnNumbers()

    /// <summary>IBANs.</summary>
    let ibans () = Properties.Ibans()

    /// <summary>ISINs.</summary>
    let isins () = Properties.Isins()

    /// <summary>ISBNs.</summary>
    let isbns () = Properties.Isbns()

    /// <summary>IP addresses.</summary>
    let ipAddresses () = Internet.IpAddresses()

    /// <summary>What <c>domains</c> calls, finding its form: only proptastic's own code calls it.</summary>
    [<ComponentModel.EditorBrowsable(ComponentModel.EditorBrowsableState.Never)>]
    let inline domainsOf (witness: ^W) (given: ^A) =
        ((^W or ^A): (static member Domains: ^A * ^W -> Domain<string>) (given, witness))

    /// <summary>What <c>emails</c> calls: only proptastic's own code calls it.</summary>
    [<ComponentModel.EditorBrowsable(ComponentModel.EditorBrowsableState.Never)>]
    let inline emailsOf (witness: ^W) (given: ^A) =
        ((^W or ^A): (static member Emails: ^A * ^W -> Domain<string>) (given, witness))

    /// <summary>What <c>urls</c> calls: only proptastic's own code calls it.</summary>
    [<ComponentModel.EditorBrowsable(ComponentModel.EditorBrowsableState.Never)>]
    let inline urlsOf (witness: ^W) (given: ^A) =
        ((^W or ^A): (static member Urls: ^A * ^W -> Domain<string>) (given, witness))

    /// <summary>Domain names: <c>domains ()</c>, under common top-level domains, or under the test's own, <c>domains (elements [ "test" ])</c>.</summary>
    let inline domains given =
        domainsOf Unchecked.defaultof<GivenOf> given

    /// <summary>Email addresses: <c>emails ()</c>, or at the test's own hosts, <c>emails (elements [ "example.com" ])</c>.</summary>
    let inline emails given =
        emailsOf Unchecked.defaultof<GivenOf> given

    /// <summary>URLs: <c>urls ()</c>, or at the test's own hosts, <c>urls (domains ())</c>.</summary>
    let inline urls given =
        urlsOf Unchecked.defaultof<GivenOf> given

    /// <summary>
    /// The value <paramref name="handle"/> names in the run taking the step, as a step as a value
    /// takes a handle it holds: <c>accounts[account]</c>.
    /// </summary>
    type Handles<'T> with
        member handles.Item
            with get (handle: Handle): 'T = unbox<'T>(handles.Resolved handle)

    /// <summary>Steps to take on a state, each try on a new one from <paramref name="start"/>: then <c>Steps.each</c> or <c>Steps.step</c>.</summary>
    let steps (start: unit -> 'State) : Steps<'State> = Properties.Steps(Func<'State>(start))

/// <summary>The handles a step as a value holds, so it's skipped while one isn't live, as a step by name is.</summary>
module internal Kept =

    /// Whether values of <paramref name="value"/> can hold a handle.
    let holds (value: Type) =
        Found.reaches [ typeof<KeptHandle> ] (HashSet()) value

    /// The handles <paramref name="value"/> holds, in its fields and what they hold.
    let rec private within (value: obj) : KeptHandle seq =
        match value with
        | null -> Seq.empty
        | :? KeptHandle as handle -> Seq.singleton handle
        | _ ->
            let kind = value.GetType()

            if FSharpType.IsUnion(kind, true) then
                snd (FSharpValue.GetUnionFields(value, kind, true)) |> Seq.collect within
            elif FSharpType.IsRecord(kind, true) then
                FSharpValue.GetRecordFields(value, true) |> Seq.collect within
            elif FSharpType.IsTuple kind then
                FSharpValue.GetTupleFields value |> Seq.collect within
            else
                Seq.empty

    /// Skips the step being taken where <paramref name="step"/> holds a handle that isn't live in its run.
    let live (step: obj) =
        let pool = Stateful.Pool.Current

        if
            within step
            |> Seq.exists (fun handle -> isNull pool || isNull (pool.Value handle))
        then
            raise (Stateful.NotLive())

/// <summary>The member a quotation <c>Domain.withMember</c> takes names.</summary>
module internal Picked =

    /// The member <paramref name="body"/> reads of <paramref name="value"/>, the lambda's
    /// parameter: a record's field, <c>trade.Quantity</c>, or a union case's, matched,
    /// <c>fun (Move (quantity = quantity)) -> quantity</c> or <c>function Expire order -> order | _ -> ""</c>.
    let rec from (value: Var) (body: Expr) : PropertyInfo option =
        match body with
        | Patterns.PropertyGet(Some(Patterns.Var read), picked, []) when read = value -> Some picked
        | Patterns.Let(bound, Patterns.PropertyGet(Some(Patterns.Var read), picked, []), Patterns.Var result) when
            read = value && result = bound
            ->
            Some picked
        | Patterns.IfThenElse(Patterns.UnionCaseTest(Patterns.Var read, _), matched, _) when read = value ->
            from value matched
        | _ -> None

/// <summary>
/// What refines or combines a domain, qualified as F# qualifies <c>List.map</c>:
/// <c>integers () |> Domain.atLeast 0</c>. <c>open Proptastic.FSharp.Domain</c> brings them bare.
/// </summary>
[<CompilationRepresentation(CompilationRepresentationFlags.ModuleSuffix)>]
module Domain =

    /// <summary>
    /// A handle the run kept and hasn't dropped, drawn as a step's argument draws one, for a step
    /// as a value to hold: <c>domain { let! account = Domain.ofHandles accounts … }</c>. Its step
    /// takes the value it names, <c>accounts[account]</c>, and is skipped while it isn't live.
    /// </summary>
    let ofHandles (handles: Handles<'T>) : Domain<Handle> = handles.Drawing()

    /// <summary>The domain's values, each made into another by <paramref name="transform"/>.</summary>
    let map (transform: 'T -> 'U) (domain: Domain<'T>) : Domain<'U> = domain.Map(Func<'T, 'U>(transform))

    /// <summary>The domain's values that <paramref name="keep"/> holds of.</summary>
    let filter (keep: 'T -> bool) (domain: Domain<'T>) : Domain<'T> = domain.Filter(Func<'T, bool>(keep))

    /// <summary>A value from the domain <paramref name="pick"/> makes of one of this domain's.</summary>
    let flatMap (pick: 'T -> Domain<'U>) (domain: Domain<'T>) : Domain<'U> =
        domain.FlatMap(Func<'T, Domain<'U>>(pick))

    /// <summary>A domain drawn by <paramref name="body"/> from a source: the function form of <c>domain { }</c>.</summary>
    let ofSource (body: Source -> 'T) : Domain<'T> =
        Properties.Domain<'T>(Func<Source, 'T>(body))

    /// <summary>What <c>Domain.excluding</c> calls, finding its form: only proptastic's own code calls it.</summary>
    [<ComponentModel.EditorBrowsable(ComponentModel.EditorBrowsableState.Never)>]
    let inline excludingOf (witness: ^W) (left: ^V) (domain: ^D) =
        ((^W or ^D): (static member Of: ^V * ^D * ^W -> ^R) (left, domain, witness))

    /// <summary>
    /// The domain without <paramref name="left"/>: values, <c>Domain.excluding [ 0 ]</c>, integers
    /// and dates staying what they were; or, of dates, days of the week,
    /// <c>Domain.excluding [ DayOfWeek.Sunday ]</c>, or what leaves a date out,
    /// <c>Domain.excluding (fun day -> day.Day = 13)</c>.
    /// </summary>
    let inline excluding left domain =
        excludingOf Unchecked.defaultof<ExcludingOf> left domain

    /// <summary>The domain, <paramref name="values"/> drawn more often, as its edges.</summary>
    let edges (values: 'T list) (domain: Domain<'T>) : Domain<'T> = domain.Edges(Array.ofList values)

    /// <summary>The domain, its values written in a pin as <paramref name="form"/> writes them.</summary>
    let writtenAs (form: 'T -> string) (domain: Domain<'T>) : Domain<'T> =
        domain.WrittenAs(Func<'T, string>(form))

    /// <summary>The domain, named <paramref name="label"/> where a check's parameter can't name it.</summary>
    let named (label: string) (domain: Domain<'T>) : Domain<'T> = domain.Named label

    /// <summary>Values at least <paramref name="bound"/>.</summary>
    let inline atLeast (bound: ^B) (domain: ^D) : ^D =
        (^D: (member AtLeast: ^B -> ^D) (domain, bound))

    /// <summary>Values at most <paramref name="bound"/>.</summary>
    let inline atMost (bound: ^B) (domain: ^D) : ^D =
        (^D: (member AtMost: ^B -> ^D) (domain, bound))

    /// <summary>Values greater than <paramref name="bound"/>.</summary>
    let inline greaterThan (bound: ^B) (domain: ^D) : ^D =
        (^D: (member GreaterThan: ^B -> ^D) (domain, bound))

    /// <summary>Values less than <paramref name="bound"/>.</summary>
    let inline lessThan (bound: ^B) (domain: ^D) : ^D =
        (^D: (member LessThan: ^B -> ^D) (domain, bound))

    /// <summary>Finite floats: no NaN or infinity.</summary>
    let inline finite (domain: ^D) : ^D =
        (^D: (member Finite: unit -> ^D) domain)

    /// <summary>Decimals with at most <paramref name="most"/> places.</summary>
    let places (most: int) (domain: Decimals) = domain.Places most

    /// <summary>Dates on the days of the week given.</summary>
    let on (weekdays: DayOfWeek list) (domain: Dates) = domain.On(Array.ofList weekdays)

    /// <summary>Times a whole number of <paramref name="step"/>s apart.</summary>
    let inline every (step: TimeSpan) (domain: ^D) : ^D =
        (^D: (member Every: TimeSpan -> ^D) (domain, step))

    /// <summary>Strings of characters from <paramref name="alphabets"/>.</summary>
    let from (alphabets: string list) (domain: Strings) = domain.From(Array.ofList alphabets)

    /// <summary>Strings that match <paramref name="regex"/>.</summary>
    let matching (regex: string) (domain: Strings) =
        Said.inFSharp (fun () -> domain.Matching regex)

    /// <summary>Strings with a character other than white space.</summary>
    let nonBlank (domain: Strings) = domain.NonBlank()

    /// <summary>Strings with no line break.</summary>
    let singleLine (domain: Strings) = domain.SingleLine()

    /// <summary>Strings that may hold half a surrogate pair alone.</summary>
    let loneSurrogates (domain: Strings) = domain.LoneSurrogates()

    /// <summary>Strings of about <paramref name="average"/> characters.</summary>
    let averageLength (average: float) (domain: Strings) = domain.AverageLength average

    /// <summary>The bytes as base64 text, standard and padded unless refined: <c>bytes () |> Domain.inBase64</c>.</summary>
    let inBase64 (domain: Bytes) = domain.InBase64()

    /// <summary>Base64 text in the URL-safe alphabet.</summary>
    let urlSafe (domain: InBase64) = domain.UrlSafe()

    /// <summary>Base64 text without its padding.</summary>
    let unpadded (domain: InBase64) = domain.Unpadded()

    /// <summary>The bytes as hex text: <c>bytes () |> Domain.inHex</c>.</summary>
    let inHex (domain: Bytes) = domain.InHex()

    /// <summary>Encoded text a strict decoder must refuse: <c>bytes () |> Domain.inHex |> Domain.nonCanonical</c>.</summary>
    let inline nonCanonical (domain: ^D) : Domain<string> =
        (^D: (member NonCanonical: unit -> Domain<string>) domain)

    /// <summary>Dates or date-times as a spreadsheet's serial numbers: <c>dates () |> Domain.inSerials Serial.Excel1900</c>.</summary>
    let inline inSerials (system: Serial) (domain: ^D) : Domain<float> =
        (^D: (member InSerials: Serial -> Domain<float>) (domain, system))

    /// <summary>Identifiers with one character mistyped, which the check must refuse.</summary>
    let mistyped (domain: Identifiers) = domain.Mistyped()

    /// <summary>What a sized domain's refinement word is called with: a count, one bound, or two.</summary>
    type private Sizes =
        {
            Word: string
            Types: Type array
            Arguments: obj array
        }

    let private sizes (word: string) (size: obj) =
        match size with
        | :? int as count ->
            {
                Word = word
                Types = [| typeof<int> |]
                Arguments = [| count |]
            }
        | :? Size as bound ->
            {
                Word = word
                Types = [| typeof<Bound> |]
                Arguments = [| bound.Bound |]
            }
        | :? (Size * Size) as (first, second) ->
            {
                Word = word
                Types = [| typeof<Bound>; typeof<Bound> |]
                Arguments = [| first.Bound; second.Bound |]
            }
        | _ -> invalidArg "size" $"proptastic: Domain.{word} takes a count, a Size, or two: {size}"

    /// <summary>
    /// <paramref name="domain"/> refined by its word <paramref name="said"/>, called on it, or on
    /// the C# domain an F# one converts: a list's <c>Lists</c>, a string's <c>Strings</c>.
    /// </summary>
    let private refined (said: Sizes) (domain: obj) : obj =
        let call (target: obj) =
            match
                target
                    .GetType()
                    .GetMethod(said.Word.Substring(0, 1).ToUpperInvariant() + said.Word.Substring 1, said.Types)
            with
            | null ->
                invalidArg
                    "domain"
                    $"proptastic: Domain.{said.Word} refines lists, sets, maps, strings and bytes, not {target.GetType().Name}"
            | refine -> refine.Invoke(target, said.Arguments)

        let kind = domain.GetType()

        if
            kind.IsGenericType
            && kind.GetGenericTypeDefinition() = typedefof<Converted<obj, obj>>
        then
            let flags = BindingFlags.NonPublic ||| BindingFlags.Instance
            let inner = kind.GetProperty("Inner", flags).GetValue domain
            let convert = kind.GetProperty("Convert", flags).GetValue domain

            Activator.CreateInstance(kind, flags ||| BindingFlags.Public, null, [| call inner; convert |], null)
        else
            call domain

    /// <summary>Collections of a size: <c>Domain.ofSize 5</c>, <c>Domain.ofSize (AtMost 10)</c>, <c>Domain.ofSize (AtLeast 1, AtMost 50)</c>.</summary>
    let ofSize (size: 'Size) (domain: 'D :> Domain<'T>) : 'D =
        refined (sizes "ofSize" (box size)) domain :?> 'D

    /// <summary>Strings of a length: <c>Domain.ofLength 5</c>, <c>Domain.ofLength (AtLeast 1)</c>, <c>Domain.ofLength (AtLeast 1, AtMost 50)</c>.</summary>
    let ofLength (length: 'Size) (domain: 'D :> Domain<'T>) : 'D =
        refined (sizes "ofLength" (box length)) domain :?> 'D

    /// <summary>Collections or strings with something in them.</summary>
    let nonEmpty (domain: 'D :> Domain<'T>) : 'D =
        refined
            {
                Word = "nonEmpty"
                Types = [||]
                Arguments = [||]
            }
            domain
        :?> 'D

    /// <summary>Collections of about <paramref name="average"/> elements.</summary>
    let averageSize (average: float) (domain: 'D :> Domain<'T>) : 'D =
        refined
            {
                Word = "averageSize"
                Types = [| typeof<float> |]
                Arguments = [| average |]
            }
            domain
        :?> 'D

    /// <summary>
    /// An <c>any</c> with one member, a record's field or a union case's, given a domain of its
    /// own: <c>any&lt;Trade&gt; () |> Domain.withMember &lt;@ fun trade -> trade.Quantity @&gt; (integers () |> Domain.atLeast 1)</c>.
    /// A union case's field is named by matching it: <c>&lt;@ fun (Move (quantity = quantity)) -> quantity @&gt;</c>,
    /// or, of a union of several cases, <c>&lt;@ function Deposit (amount = amount) -> amount | _ -> 0L @&gt;</c>.
    /// The vocabulary's <c>with</c>, a keyword in F#.
    /// </summary>
    let withMember (pick: Expr<'T -> 'Member>) (values: Domain<'Member>) (any: Domain<'T>) : Domain<'T> =
        let picked =
            match pick with
            | Patterns.Lambda(value, body) -> Picked.from value body
            | _ -> None

        let owner, name =
            match picked with
            | Some picked -> picked.DeclaringType, picked.Name
            | None ->
                invalidArg
                    "pick"
                    $"proptastic: Domain.withMember names a member, <@ fun value -> value.Member @>: {pick}"

        match Anys.given any, box any with
        | Some given, _ ->
            Anys.make<'T>(given.With(owner, name, Converted<'Member, obj>(values, (fun drawn -> box drawn))))
        | None, (:? Any<'T> as csharp) ->
            let expression =
                LeafExpressionConverter.QuotationToLambdaExpression(<@ Func<'T, 'Member>(%pick) @>)

            csharp.With<'Member>(expression, values)
        | None, _ -> invalidArg "any" "proptastic: Domain.withMember gives a member of an any<…> () a domain"

/// <summary>
/// What builds steps, qualified as <see cref="Domain"/>'s words are: <c>Steps.each</c>,
/// <c>Steps.step</c>, <c>Steps.onlyWhen</c> and <c>Steps.invariant</c>.
/// </summary>
[<CompilationRepresentation(CompilationRepresentationFlags.ModuleSuffix)>]
module Steps =

    /// <summary>
    /// Steps as values, such as a union's cases: each step one drawn from <paramref name="steps"/>,
    /// taken by <paramref name="take"/> on the state. A failure shows each as its value, and its pin
    /// replays them: <c>example [Push 1; Pop]</c>.
    /// </summary>
    let each (steps: Domain<'Step>) (take: 'State -> 'Step -> unit) (start: Steps<'State>) : Steps<'State> =
        if not start.Kinds.IsEmpty then
            invalidOp "proptastic: Steps.each takes the steps from steps (fun () -> …) before any other step"

        match Anys.given steps |> Option.bind (fun given -> Found.ungiven given typeof<'Step>) with
        | Some field -> invalidArg "steps" (Refusals.ungiven field)
        | None -> ()

        if Kept.holds typeof<'Step> then
            let taking state step =
                Kept.live (box step)
                take state step

            Properties.StepsDrawingHandles(start.Start, steps, Action<'State, 'Step>(taking))
        else
            Properties.Steps(start.Start, steps, Action<'State, 'Step>(take))

    /// <summary>What <c>Steps.onlyWhen</c> calls, finding its form by its precondition: only proptastic's own code calls it.</summary>
    [<ComponentModel.EditorBrowsable(ComponentModel.EditorBrowsableState.Never)>]
    let inline onlyWhenOf (witness: ^W) (holds: 'State -> ^R) (steps: Steps<'State>) =
        ((^W or ^R): (static member When: ('State -> ^R) * Steps<'State> * ^W -> Steps<'State>) (holds, steps, witness))

    /// <summary>
    /// The step before this is taken only when <paramref name="holds"/> says the state allows it:
    /// <c>Steps.onlyWhen (fun stack -> stack.Count > 0)</c>. After <c>Steps.each</c>, it says
    /// whether the state allows the step drawn, case by case:
    /// <c>Steps.onlyWhen (fun stack step -> match step with Pop -> stack.Count > 0 | _ -> true)</c>.
    /// A step it doesn't allow is skipped. The vocabulary's <c>when</c>, a keyword in F#.
    /// </summary>
    let inline onlyWhen (holds: 'State -> ^R) (steps: Steps<'State>) : Steps<'State> =
        onlyWhenOf Unchecked.defaultof<OnlyWhenOf> holds steps

    /// <summary>What holds at the start and after every step: a failure names it.</summary>
    let invariant (name: string) (holds: 'State -> bool) (steps: Steps<'State>) =
        steps.Invariant(name, Func<'State, bool>(holds))

    /// <summary>What <c>Steps.step</c> calls, finding its form by its arguments: only proptastic's own code calls it.</summary>
    [<ComponentModel.EditorBrowsable(ComponentModel.EditorBrowsableState.Never)>]
    // The witness is how F# picks Steps.step's form; the four after it are Steps.step's own.
    // fsharplint:disable-next-line MaxNumberOfFunctionParameters
    let inline stepOf (witness: ^W) (name: string) (arguments: ^A) (take: ^F) (steps: ^S) =
        // The witness member's own: Steps.step's four and the witness.
        // fsharplint:disable-next-line MaxNumberOfItemsInTuple
        ((^W or ^A): (static member Of: ^A * ^F * ^S * string * ^W -> ^S) (arguments, take, steps, name, witness))

    /// <summary>What <c>Steps.stepAsync</c> calls, finding its form: only proptastic's own code calls it.</summary>
    [<ComponentModel.EditorBrowsable(ComponentModel.EditorBrowsableState.Never)>]
    // The witness is how F# picks Steps.stepAsync's form; the four after it are its own.
    // fsharplint:disable-next-line MaxNumberOfFunctionParameters
    let inline stepAsyncOf (witness: ^W) (name: string) (arguments: ^A) (take: ^F) (steps: ^S) =
        // The witness member's own: Steps.stepAsync's four and the witness.
        // fsharplint:disable-next-line MaxNumberOfItemsInTuple
        ((^W or ^A): (static member Of: ^A * ^F * ^S * string * ^W -> ^R) (arguments, take, steps, name, witness))

    /// <summary>What <c>Steps.stepAsync</c> calls, so a step that returns no task or async doesn't compile: only proptastic's own code calls it.</summary>
    [<ComponentModel.EditorBrowsable(ComponentModel.EditorBrowsableState.Never)>]
    let inline stepAwaits (witness: ^W) (awaiting: ^R) =
        ((^W or ^R): (static member TaskOrAsync: ^R * ^W -> ^S) (awaiting, witness))

    /// <summary>
    /// A step that awaits, named <paramref name="name"/>, its arguments as <c>Steps.step</c>'s:
    /// <c>Steps.stepAsync "save" (strings ()) (fun shelf title -> task { … })</c>, a task, a
    /// <c>task { }</c> or an <c>async { }</c>, each taken to its end before the next step.
    /// </summary>
    let inline stepAsync (name: string) (arguments: ^A) (take: ^F) (steps: ^S) =
        stepAwaits
            Unchecked.defaultof<AStepAwaits>
            (stepAsyncOf Unchecked.defaultof<StepAsyncOf> name arguments take steps)

    /// <summary>
    /// Values steps make that later steps use, named for what they are: in an argument's place,
    /// <c>Steps.handles "account"</c> draws one the run kept and hasn't dropped. A step keeps one
    /// with <c>accounts.Keep account</c>, and lets it go with <c>accounts.Drop account</c>.
    /// </summary>
    let handles<'T> (name: string) : Handles<'T> = Properties.Handles<'T> name

    /// <summary>A step's argument drawn from a domain the state gives, as it is when the run reaches the step: <c>Steps.fromState (fun (purse: Purse) -> integers () |> Domain.atMost purse.Cents)</c>.</summary>
    let fromState (domain: 'State -> #Domain<'T>) : Argument<'T> =
        Properties.FromState<'State, 'T>(Func<'State, Domain<'T>>(fun state -> domain state :> Domain<'T>))

    /// <summary>Inside a step on threads: what the step saw, which the steps one at a time must give too, in some order; anywhere else it does nothing.</summary>
    let record (value: obj) = Properties.Record value

    /// <summary>
    /// A named lock for the state of steps on threads, <c>Steps.lock "account"</c>, so a failure
    /// names it: take it with <c>guard.Enter()</c> and <c>guard.Exit()</c> in a <c>try … finally</c>.
    /// Taking it is a point where another thread may run; off a schedule it's a plain lock. F#'s
    /// own <c>lock</c> is one too, in a build proptastic's build step rewrites.
    /// </summary>
    let lock (name: string) = Properties.Lock name

    /// <summary>
    /// One thread's steps, in order, pinning steps on threads: by name, <c>Steps.thread [ Step("withdraw", 1L) ]</c>,
    /// or as the values <c>Steps.each</c> draws, <c>Steps.thread [ Withdraw 1L ]</c>.
    /// </summary>
    let thread (steps: 'Step list) : Part = Properties.Thread(Pins.ofList steps)

    /// <summary>The steps taken on one thread before the threads start, pinning steps on threads, before the <c>Steps.thread</c>s, as <c>Steps.thread</c> takes them.</summary>
    let first (steps: 'Step list) : Part = Properties.First(Pins.ofList steps)

    /// <summary>
    /// A step named <paramref name="name"/>: with no argument, <c>Steps.step "pop" () (fun stack -> …)</c>;
    /// one, <c>Steps.step "push" (integers ()) (fun stack item -> …)</c>; or a tuple of up to four,
    /// <c>Steps.step "move" (strings (), integers ()) (fun bank owner amount -> …)</c>.
    /// </summary>
    let inline step (name: string) (arguments: ^A) (take: ^F) (steps: ^S) =
        stepOf Unchecked.defaultof<StepOf> name arguments take steps

/// <summary>
/// The alphabets <c>Domain.from</c> takes, as C#'s <c>Properties</c> has them:
/// <c>strings () |> Domain.from [ Alphabets.uppercase; Alphabets.digits ]</c>.
/// </summary>
[<RequireQualifiedAccess>]
module Alphabets =
    // Each literal is a word of the vocabulary, Alphabets.digits in every edition, cased as F#
    // cases a value.
    // fsharplint:disable LiteralNames
    /// <summary>0 to 9.</summary>
    [<Literal>]
    let digits = Properties.Digits

    /// <summary>0 to 9, a to f and A to F.</summary>
    [<Literal>]
    let hexDigits = Properties.HexDigits

    /// <summary>a to z.</summary>
    [<Literal>]
    let lowercase = Properties.Lowercase

    /// <summary>A to Z.</summary>
    [<Literal>]
    let uppercase = Properties.Uppercase

    /// <summary>a to z and A to Z.</summary>
    [<Literal>]
    let letters = Properties.Letters

    /// <summary>Letters and digits.</summary>
    [<Literal>]
    let alphanumeric = Properties.Alphanumeric

    /// <summary>The printable ASCII characters, the space among them.</summary>
    [<Literal>]
    let printableAscii = Properties.PrintableAscii

    /// <summary>The space, tab, and line and page breaks.</summary>
    [<Literal>]
    let whitespace = Properties.Whitespace
