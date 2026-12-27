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
