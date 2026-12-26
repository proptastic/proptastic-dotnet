namespace Proptastic.FSharp

open System
open System.Reflection
open System.Threading.Tasks
open Proptastic
open Proptastic.Report
open Proptastic.Running

/// How an F# check runs: through the core's own run, as C#'s does, with F#'s names, its test's
/// identity from <see cref="Caller"/>, and F#'s dialect spoken while it runs.
module internal Running =

    /// Whether a parameter's name is one a failure shows: F# calls what a pattern or a discard
    /// binds <c>_arg1</c>, which names nothing.
    let private shown (name: string) =
        not (String.IsNullOrEmpty name)
        && not (name.StartsWith "_")
        && not (name.StartsWith "<")

    /// The names <paramref name="check"/>'s parameters give its <paramref name="count"/> draws,
    /// <c>xs</c> in <c>fun xs -> …</c>, read from the closure F# compiles it to; null for each
    /// where it can't say.
    let names (check: obj) (count: int) : string array =
        let invoke =
            check.GetType().GetMethods(BindingFlags.Public ||| BindingFlags.Instance)
            |> Array.tryFind (fun called -> called.Name = "Invoke" && called.GetParameters().Length = count)

        match invoke with
        | Some called ->
            called.GetParameters()
            |> Array.map (fun parameter -> if shown parameter.Name then parameter.Name else null)
        | None -> Array.create count null

    /// The draws' values, each as its type, so a check's typed parameters take them.
    let inline value<'T> (values: obj array) (place: int) : 'T = unbox<'T> values[place]

    /// A body that fails the try where <paramref name="check"/> returns false, saying where it is.
    let falseFails (file: string) (line: int) (holds: obj array -> bool) =
        fun (values: obj array) ->
            if not (holds values) then
                raise (ReturnedFalse(file, line, Returned.from file line))

    /// The body of a check that returns <typeparamref name="Result"/>: false failing the try where
    /// it's a <c>bool</c>, so it's never dropped; else what it returns, nothing, ignored.
    let body<'Result> (check: obj array -> 'Result) : string -> int -> obj array -> unit =
        if typeof<'Result> = typeof<bool> then
            fun file line -> falseFails file line (fun values -> unbox<bool>(box (check values)))
        else
            fun _ _ values -> check values |> ignore

    /// The body of a check that awaits: its task, or its <c>async</c>, run to its end. A cancelled
    /// one throws, failing the try, as a cancelled task does in C#.
    let awaiting<'Result> (check: obj array -> obj) =
        fun (values: obj array) ->
            match check values with
            | :? Task as running -> running.GetAwaiter().GetResult()
            // A check is run to its end before the next try, so an async one is run to its end here,
            // as a task is by GetResult.
            // fsharplint:disable-next-line NoAsyncRunSynchronouslyInLibrary
            | :? Async<unit> as running -> Async.RunSynchronously running
            | _ -> ()

    /// The chain's check run now, F#'s dialect spoken, for the test calling: <paramref name="body"/>
    /// over each input, <paramref name="check"/> the closure whose parameters name the draws.
    let run (chain: Chain) (types: Type list) (check: obj) (body: (string -> int -> obj array -> unit)) =
        let struct (test, file, line) = Caller.at ()
        let names = names check types.Length

        let asked =
            chain.Asked(names, check.GetType().Assembly, Action<obj array>(body file line), struct (test, file, line))

        use _ = Dialect.Spoken(FSharpDialect types)
        Run(asked).Check()

    /// As <see cref="run"/>, but on a thread of the pool, for a check that awaits: the task it returns ends with the run.
    let runAsync (chain: Chain) (types: Type list) (check: obj) (body: obj array -> unit) : Task =
        let struct (test, file, line) = Caller.at ()
        let names = names check types.Length

        let asked =
            chain.Asked(names, check.GetType().Assembly, Action<obj array>(body), struct (test, file, line))

        use _ = Dialect.Spoken(FSharpDialect types)
        let run = Run(asked)
        Task.Run(fun () -> run.Check())

    /// The chain followed against a model now, F#'s dialect spoken, for the test calling:
    /// <paramref name="answer"/> the closure whose parameters name the draws, and
    /// <paramref name="follow"/> what runs what's asked against the model.
    let follow (chain: Chain) (types: Type list) (answer: obj) (follow: Asked -> unit) =
        let struct (test, file, line) = Caller.at ()
        let names = names answer types.Length

        let asked =
            chain.Asked(names, answer.GetType().Assembly, Action<obj array>(ignore), struct (test, file, line))

        use _ = Dialect.Spoken(FSharpDialect types)
        follow asked

    /// The test's assembly: <paramref name="found"/>, the first frame of the test's own; or where
    /// there's none, <paramref name="entry"/>, the process's entry assembly. A host may have none,
    /// as Unity's and an unmanaged one may, and the run then refuses rather than take a null.
    let internal testsOf (found: Assembly option) (entry: Assembly) =
        match found with
        | Some assembly -> assembly
        | None when not (isNull entry) -> entry
        | None ->
            invalidOp
                "proptastic: no frame on the stack is the test's own, and the process has no entry assembly, so the test's assembly can't be found: run the property from a test"

    /// The test's assembly, for a run with no check of its own to read it from: the caller's.
    let tests () =
        let struct (test, file, line) = Caller.at ()

        let frame =
            Diagnostics.StackTrace(false).GetFrames()
            |> Array.tryFind (fun frame ->
                match frame.GetMethod() with
                | null -> false
                | called ->
                    not (isNull called.DeclaringType)
                    && not (Identity.Library called.DeclaringType.Assembly)
                    && called.DeclaringType.Assembly <> typeof<obj>.Assembly)

        let assembly =
            testsOf (frame |> Option.map _.GetMethod().DeclaringType.Assembly) (Assembly.GetEntryAssembly())

        assembly, struct (test, file, line)
