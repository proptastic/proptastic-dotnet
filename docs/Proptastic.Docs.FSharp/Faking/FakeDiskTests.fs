// Testing a fake in F#: a disk in memory and a folder on the real disk, given the same calls, and
// the call they answer differently; then the fake, fixed to refuse what the real disk refuses.
module Faking.FakeDiskTests

open System
open System.IO
open Proptastic.Docs.Support
open Proptastic.FSharp
open Xunit

// snippet: fsharp-faking-disk
/// What the watchlist needs of a disk. A call it refuses raises an IOException.
type Disk =
    {
        Create: string -> unit
        Append: string -> string -> unit
        Rename: string -> string -> unit
        Lines: string -> string list
    }
// end snippet

// snippet: fsharp-faking-fake
/// A disk in memory, for fast tests.
let fakeDisk () =
    let files = ref Map.empty

    let lines file =
        Map.tryFind file files.Value |> Option.defaultValue []

    let write file lines =
        files.Value <- Map.add file lines files.Value

    {
        Create = fun file -> write file []
        Append = fun file line -> write file (lines file @ [ line ])
        Rename =
            fun source target ->
                let moved = lines source
                files.Value <- Map.remove source files.Value
                write target moved
        Lines = lines
    }
// end snippet

// snippet: fsharp-faking-real
/// A folder on the real disk.
let realDisk folder =
    let at file = Path.Combine(folder, file)

    {
        Create = fun file -> File.WriteAllText(at file, "")
        Append = fun file line -> File.AppendAllLines(at file, [ line ])
        Rename =
            fun source target ->
                File.Move(at source, at target, overwrite = true)
        Lines =
            fun file ->
                if File.Exists(at file) then
                    List.ofArray (File.ReadAllLines(at file))
                else
                    []
    }
// end snippet

/// A folder for each real disk, each removed with these.
type Folders() =
    let root = Directory.CreateTempSubdirectory "faking-"
    let mutable made = 0

    /// A real disk in a folder of its own.
    member _.Next() =
        made <- made + 1
        realDisk (root.CreateSubdirectory(string made).FullName)

    interface IDisposable with
        member _.Dispose() = root.Delete(recursive = true)

// snippet: fsharp-faking-both
let files = [ "watchlist"; "watchlist.new" ]

/// What a disk said to a call.
type Said =
    | Worked
    | Refused

/// A real disk and a fake one, given the same calls.
type Both =
    {
        Real: Disk
        Fake: Disk
    }

    override _.ToString() = "a folder and a fake"

/// Makes the call on a disk, and says whether it worked.
let tell call disk =
    try
        call disk
        Worked
    with :? IOException ->
        Refused

/// Makes the call on each, and checks a caller couldn't tell them apart.
let onBoth call both =
    Assert.Equal(tell call both.Real, tell call both.Fake)

    for file in files do
        Assert.Equal<string list>(both.Real.Lines file, both.Fake.Lines file)
// end snippet

/// The fake, refusing what a real disk refuses.
let fixedDisk () =
    let files = ref Map.empty

    let lines file =
        Map.tryFind file files.Value |> Option.defaultValue []

    let write file lines =
        files.Value <- Map.add file lines files.Value

    {
        Create = fun file -> write file []
        Append = fun file line -> write file (lines file @ [ line ])
        // snippet: fsharp-faking-fixed
        Rename =
            fun source target ->
                match Map.tryFind source files.Value with
                | Some moved ->
                    files.Value <- Map.remove source files.Value
                    write target moved
                | None -> raise (FileNotFoundException("No such file", source))
        // end snippet
        Lines = lines
    }

// snippet: fsharp-faking-steps
/// The calls to make on both disks.
let calls start =
    let files = elements files
    let symbols = elements [ "AAPL"; "MSFT"; "NVDA" ]

    steps start
    |> Steps.step "create" files (fun both file ->
        both |> onBoth (fun disk -> disk.Create file))
    |> Steps.step "append" (files, symbols) (fun both file symbol ->
        both |> onBoth (fun disk -> disk.Append file symbol))
    |> Steps.step "rename" (files, files) (fun both source target ->
        both |> onBoth (fun disk -> disk.Rename source target))
// end snippet

// snippet: fsharp-faking-property
[<Fact; FailsOnPurpose("faking")>]
let ``the fake does what the real disk does`` () =
    use folders = new Folders()

    forAll (
        calls (fun () ->
            {
                Real = folders.Next()
                Fake = fakeDisk ()
            })
    )
    |> check ()
// end snippet

[<Fact>]
let ``the fixed fake does what the real disk does`` () =
    use folders = new Folders()

    forAll (
        calls (fun () ->
            {
                Real = folders.Next()
                Fake = fixedDisk ()
            })
    )
    |> check ()
