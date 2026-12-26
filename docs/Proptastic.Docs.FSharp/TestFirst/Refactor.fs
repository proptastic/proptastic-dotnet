// Refactoring with properties in F#: Pages.count's two divisions made one, which the last-page
// property catches at no items, the fix, and the refactor checked against the code it replaces.

namespace TestFirst.Refactor

open System
open Proptastic.Docs.Support
open Proptastic.FSharp
open Xunit

// snippet: fsharp-test-first-refactor
/// How many pages a list of items needs, a number of items to a page.
module Pages =
    let count (items: int) (perPage: int) = (items - 1) / perPage + 1
// end snippet

// snippet: fsharp-test-first-pages-before
/// The pages a list needs, as the code said it before the refactor.
module PagesBefore =
    let count (items: int) (perPage: int) =
        items / perPage + (if items % perPage = 0 then 0 else 1)
// end snippet

/// The refactor to one division, which the second property catches.
module PagesTests =
    [<Fact>]
    let ``every item has a place`` () =
        forAll (
            integers () |> Domain.atLeast 0,
            integers () |> Domain.atLeast 1
        )
        |> example ( (* items *) 1, (* perPage *) 1)
        |> example ( (* items *) 2, (* perPage *) 1)
        |> example ( (* items *) 1, (* perPage *) 2)
        |> example ( (* items *) 2, (* perPage *) Int32.MaxValue)
        |> check (fun items perPage ->
            let pages = Pages.count items perPage
            let places = int64 pages * int64 perPage

            Assert.True(
                places >= int64 items,
                $"{places} places for {items} items"
            ))

    [<Fact; FailsOnPurpose("test-first")>]
    let ``the last page is never empty`` () =
        forAll (
            integers () |> Domain.atLeast 0,
            integers () |> Domain.atLeast 1
        )
        |> example ( (* items *) 2, (* perPage *) 2)
        |> check (fun items perPage ->
            let pages = Pages.count items perPage
            let beforeTheLast = int64 (pages - 1) * int64 perPage

            Assert.True(
                beforeTheLast < int64 items,
                $"{beforeTheLast} before the last page"
            ))

/// The refactor checked against the code it replaces, which it disagrees with at no items.
module ReferenceTests =
    [<FailsOnPurpose("test-first")>]
    // snippet: fsharp-test-first-agrees
    [<Fact>]
    let ``agrees with the code it replaces`` () =
        forAll (
            integers () |> Domain.atLeast 0,
            integers () |> Domain.atLeast 1
        )
        |> check (fun items perPage ->
            let before = PagesBefore.count items perPage
            Assert.Equal(before, Pages.count items perPage))
    // end snippet


namespace TestFirst.Refactored

open System
open Proptastic.FSharp
open Xunit

// snippet: fsharp-test-first-refactored
/// How many pages a list of items needs, a number of items to a page.
module Pages =
    let count (items: int) (perPage: int) =
        if items = 0 then 0 else (items - 1) / perPage + 1
// end snippet

/// The refactor done right: both properties pass, and it agrees with the code it replaces.
module PagesTests =
    [<Fact>]
    let ``every item has a place`` () =
        forAll (
            integers () |> Domain.atLeast 0,
            integers () |> Domain.atLeast 1
        )
        |> example ( (* items *) 1, (* perPage *) 1)
        |> example ( (* items *) 2, (* perPage *) 1)
        |> example ( (* items *) 1, (* perPage *) 2)
        |> example ( (* items *) 2, (* perPage *) Int32.MaxValue)
        |> check (fun items perPage ->
            let pages = Pages.count items perPage
            let places = int64 pages * int64 perPage

            Assert.True(
                places >= int64 items,
                $"{places} places for {items} items"
            ))

    // snippet: fsharp-test-first-refactored-last-page
    [<Fact>]
    let ``the last page is never empty`` () =
        forAll (
            integers () |> Domain.atLeast 0,
            integers () |> Domain.atLeast 1
        )
        |> example ( (* items *) 2, (* perPage *) 2)
        |> example ( (* items *) 0, (* perPage *) 2)
        |> check (fun items perPage ->
            let pages = Pages.count items perPage
            let beforeTheLast = int64 (pages - 1) * int64 perPage

            Assert.True(
                beforeTheLast < int64 items,
                $"{beforeTheLast} before the last page"
            ))
    // end snippet

    [<Fact>]
    let ``agrees with the code it replaces`` () =
        forAll (
            integers () |> Domain.atLeast 0,
            integers () |> Domain.atLeast 1
        )
        |> check (fun items perPage ->
            let before = TestFirst.Refactor.PagesBefore.count items perPage
            Assert.Equal(before, Pages.count items perPage))
