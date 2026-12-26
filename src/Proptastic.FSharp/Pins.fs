namespace Proptastic.FSharp

open System
open System.Collections.Generic
open System.Threading.Tasks
open Proptastic

open Proptastic.Report
open Proptastic.Running

/// <summary>
/// A step pinned by its name, as a failure's pin writes it: <c>Step("deposit", Handle("account", 1), 5L)</c>,
/// in a list, <c>|> example [ Step("open"); Step("deposit", Handle("account", 1), 5L) ]</c>, or in
/// a thread's, <c>Steps.thread [ Step("withdraw", 1L) ]</c>.
/// </summary>
[<Sealed>]
type Step(name: string, [<ParamArray>] arguments: obj array) =
    /// <summary>The step's name.</summary>
    member _.Name = name

    /// <summary>What the step was given, in order.</summary>
    member _.Arguments = arguments

    /// <summary>The step as the core pins it.</summary>
    member internal _.Pinned = Properties.Step(name, arguments)

    override _.ToString() =
        string (Properties.Step(name, arguments))

/// <summary>What a pin of steps gives the core: a step by its name, or a value of the steps as values, pinned as itself.</summary>
module internal Pins =

    /// <paramref name="steps"/> as the core pins them: <c>Step</c>s by name, or values a domain draws, each pinned as itself.
    let ofList (steps: 'Step list) : Proptastic.Step array =
        match box steps with
        | :? (Step list) as named -> named |> List.map (fun step -> step.Pinned) |> Array.ofList
        | :? (Proptastic.Step list) as named -> Array.ofList named
        | _ -> steps |> List.map (fun value -> Proptastic.Step.Of(box value)) |> Array.ofList

/// <summary>
/// A value steps kept, as a pin names it: <c>Handle("account", 1)</c>, the first the run's
/// <c>Steps.handles "account"</c> kept, in a step's argument's place.
/// </summary>
type Handle = KeptHandle
