// When a write fails in F#: a watchlist saved in place, which a failed save empties, and saved
// beside then renamed over, which a failed save leaves as it was.
module FailingWrites.WatchlistTests

open System.IO
open Proptastic.Docs.Support
open Proptastic.FSharp
open Xunit

// snippet: fsharp-failing-disk
/// What the watchlist needs of a disk. Any call can raise.
type Disk =
    {
        Create: string -> unit
        Append: string -> string -> unit
        Rename: string -> string -> unit
        Lines: string -> string list
    }
// end snippet

// snippet: fsharp-failing-save-in-place
/// Saves the watchlist, a symbol a line.
let save disk symbols =
    disk.Create "watchlist"

    for symbol in symbols do
        disk.Append "watchlist" symbol
// end snippet

// snippet: fsharp-failing-fake-disk
/// A disk in memory, and a function that lets that many calls work, then
/// fails one.
let flakyDisk () =
    let files = ref Map.empty
    let left = ref System.Int32.MaxValue

    let call () =
        left.Value <- left.Value - 1

        if left.Value < 0 then
            raise (IOException "No space left on device")

    let write file lines =
        call ()
        files.Value <- Map.add file lines files.Value

    let disk =
        {
            Create = fun file -> write file []
            Append = fun file line -> write file (files.Value[file] @ [ line ])
            Rename =
                fun from target ->
                    write target files.Value[from]
                    files.Value <- Map.remove from files.Value
            Lines =
                fun file ->
                    Map.tryFind file files.Value |> Option.defaultValue []
        }

    disk, fun calls -> left.Value <- calls
// end snippet

// snippet: fsharp-failing-property
let watchlists = lists (elements [ "AAPL"; "MSFT"; "NVDA" ])
let calls = integers () |> Domain.atLeast 0 |> Domain.atMost 9

[<Fact; FailsOnPurpose("failing")>]
let ``a failed save keeps the old list`` () =
    forAll (watchlists, watchlists, calls)
    |> check (fun old updated worked ->
        let disk, failAfter = flakyDisk ()
        save disk old

        failAfter worked

        let failed =
            try
                save disk updated
                false
            with :? IOException ->
                true

        let expected = if failed then old else updated
        Assert.Equal<string list>(expected, disk.Lines "watchlist"))
// end snippet

// snippet: fsharp-failing-save-beside
/// Saves beside the watchlist, then puts the whole of it in place.
let saveWhole disk symbols =
    disk.Create "watchlist.new"

    for symbol in symbols do
        disk.Append "watchlist.new" symbol

    disk.Rename "watchlist.new" "watchlist"
// end snippet

// snippet: fsharp-failing-whole-property
[<Fact>]
let ``a failed save of the whole keeps the old list`` () =
    forAll (watchlists, watchlists, calls)
    |> check (fun old updated worked ->
        let disk, failAfter = flakyDisk ()
        saveWhole disk old

        failAfter worked

        let failed =
            try
                saveWhole disk updated
                false
            with :? IOException ->
                true

        require 25.0 failed "the save failed"

        let expected = if failed then old else updated
        Assert.Equal<string list>(expected, disk.Lines "watchlist"))
// end snippet
