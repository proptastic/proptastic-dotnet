namespace Proptastic.FSharp

open System
open System.Diagnostics
open System.Reflection
open Proptastic.Running

/// Which test is calling, as F# can't say it at the call: a let-bound function gets no caller
/// information. The test framework's running test names the method where it says one (xUnit
/// v3, NUnit, MSTest); the stack gives the rest, and the file and line.
module internal Caller =

    /// The name the running test's framework gives its method; null under any other framework.
    let private running () =
        let named =
            [
                TestClasses.Read("xunit.v3.core", "Xunit.TestContext", "Current", "TestMethod", "MethodName")
                TestClasses.Read(
                    "nunit.framework",
                    "NUnit.Framework.TestContext",
                    "CurrentContext",
                    "Test",
                    "MethodName"
                )
            ]

        named
        |> List.tryPick (function
            | :? string as name when name <> "" -> Some name
            | _ -> None)

    /// Whether <paramref name="frame"/> is the test's own code: not proptastic's, nor a method the
    /// compiler made, <c>&lt;check&gt;__debug@4</c>.
    let private ours (frame: StackFrame) =
        match frame.GetMethod() with
        | null -> false
        | called ->
            not (isNull called.DeclaringType)
            && not (Identity.Library called.DeclaringType.Assembly)
            && not (called.DeclaringType.Assembly = typeof<obj>.Assembly)
            && not (called.Name.StartsWith "<")

    /// The name of a test <paramref name="called"/> runs: its method's, or where it's a closure
    /// a framework holds, as Expecto's tests are, the value it's in and its line,
    /// <c>tests line 11</c>, as the closure's own method is <c>Invoke</c> in every one.
    let private named (called: MethodBase) (line: int) =
        match called.DeclaringType.Name.IndexOf '@' with
        | at when at > 0 && called.Name = "Invoke" -> $"{called.DeclaringType.Name.Substring(0, at)} line {line}"
        | _ -> called.Name

    /// The file a frame names, where it names one: an IL2CPP player built without file and line
    /// numbers names every frame's <c>&lt;00000000000000000000000000000000&gt;</c>, which is no
    /// path, and Mono's path methods refuse it.
    let file (named: string) =
        match named with
        | null -> None
        | named when named.StartsWith "<" -> None
        | named -> Some named

    /// The test calling now: its method's name, as its framework says it, else the calling
    /// method's; and the file and line of the call, "" and 0 where the symbols don't say.
    let at () =
        let frames = StackTrace(true).GetFrames() |> Array.filter ours
        let name = running ()

        let frame = Array.tryHead frames

        let file, line =
            match frame with
            | Some frame ->
                match file (frame.GetFileName()) with
                | Some named -> named, frame.GetFileLineNumber()
                | None -> "", 0
            | None -> "", 0

        let test =
            match name, frame with
            | Some name, _ -> name
            | None, Some frame -> named (frame.GetMethod()) line
            | None, None -> ""

        struct (test, file, line)
