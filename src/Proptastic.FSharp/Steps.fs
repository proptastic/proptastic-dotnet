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
    // Rule 16's exception: F#'s compiler needs the witness to pick Steps.step's form; the four
    // after it are Steps.step's own.
    // fsharplint:disable-next-line MaxNumberOfFunctionParameters
    let inline stepOf (witness: ^W) (name: string) (arguments: ^A) (take: ^F) (steps: ^S) =
        // Rule 16's exception: the witness member's own, Steps.step's four and the witness.
        // fsharplint:disable-next-line MaxNumberOfItemsInTuple
        ((^W or ^A): (static member Of: ^A * ^F * ^S * string * ^W -> ^S) (arguments, take, steps, name, witness))

    /// <summary>What <c>Steps.stepAsync</c> calls, finding its form: only proptastic's own code calls it.</summary>
    [<ComponentModel.EditorBrowsable(ComponentModel.EditorBrowsableState.Never)>]
    // Rule 16's exception: F#'s compiler needs the witness to pick Steps.stepAsync's form; the
    // four after it are its own.
    // fsharplint:disable-next-line MaxNumberOfFunctionParameters
    let inline stepAsyncOf (witness: ^W) (name: string) (arguments: ^A) (take: ^F) (steps: ^S) =
        // Rule 16's exception: the witness member's own, Steps.stepAsync's four and the witness.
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
