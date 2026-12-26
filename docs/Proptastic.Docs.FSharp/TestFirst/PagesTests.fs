// The test-first guide's properties in F#, step by step: each step's tests check its own Pages,
// and the failures the guide shows are captured.

namespace TestFirst.Stub

open Proptastic.Docs.Support
open Proptastic.FSharp
open Xunit

module PagesTests =
    [<FailsOnPurpose("test-first")>]
    // snippet: fsharp-test-first-every-item
    [<Fact>]
    let ``every item has a place`` () =
        forAll (
            integers () |> Domain.atLeast 0,
            integers () |> Domain.atLeast 1
        )
        |> check (fun items perPage ->
            let pages = Pages.count items perPage
            let places = int64 pages * int64 perPage

            Assert.True(
                places >= int64 items,
                $"{places} places for {items} items"
            ))
    // end snippet


namespace TestFirst.Pinned

open Proptastic.Docs.Support
open Proptastic.FSharp
open Xunit

module PagesTests =
    [<FailsOnPurpose("test-first")>]
    // snippet: fsharp-test-first-pinned
    [<Fact>]
    let ``every item has a place`` () =
        forAll (
            integers () |> Domain.atLeast 0,
            integers () |> Domain.atLeast 1
        )
        |> example ( (* items *) 1, (* perPage *) 1)
        |> check (fun items perPage ->
            let pages = Pages.count items perPage
            let places = int64 pages * int64 perPage

            Assert.True(
                places >= int64 items,
                $"{places} places for {items} items"
            ))
    // end snippet


namespace TestFirst.Constant

open Proptastic.Docs.Support
open Proptastic.FSharp
open Xunit

module PagesTests =
    [<Fact; FailsOnPurpose("test-first")>]
    let ``every item has a place`` () =
        forAll (
            integers () |> Domain.atLeast 0,
            integers () |> Domain.atLeast 1
        )
        |> example ( (* items *) 1, (* perPage *) 1)
        |> check (fun items perPage ->
            let pages = Pages.count items perPage
            let places = int64 pages * int64 perPage

            Assert.True(
                places >= int64 items,
                $"{places} places for {items} items"
            ))

namespace TestFirst.OneEach

open Proptastic.Docs.Support
open Proptastic.FSharp
open Xunit

module PagesTests =
    [<Fact>]
    let ``every item has a place`` () =
        forAll (
            integers () |> Domain.atLeast 0,
            integers () |> Domain.atLeast 1
        )
        |> example ( (* items *) 1, (* perPage *) 1)
        |> example ( (* items *) 2, (* perPage *) 1)
        |> check (fun items perPage ->
            let pages = Pages.count items perPage
            let places = int64 pages * int64 perPage

            Assert.True(
                places >= int64 items,
                $"{places} places for {items} items"
            ))

module LastPageTests =
    [<FailsOnPurpose("test-first")>]
    // snippet: fsharp-test-first-last-page
    [<Fact>]
    let ``the last page is never empty`` () =
        forAll (
            integers () |> Domain.atLeast 0,
            integers () |> Domain.atLeast 1
        )
        |> check (fun items perPage ->
            let pages = Pages.count items perPage
            let beforeTheLast = int64 (pages - 1) * int64 perPage

            Assert.True(
                beforeTheLast < int64 items,
                $"{beforeTheLast} before the last page"
            ))
    // end snippet


namespace TestFirst.RoundDown

open Proptastic.Docs.Support
open Proptastic.FSharp
open Xunit

module PagesTests =
    [<Fact; FailsOnPurpose("test-first")>]
    let ``every item has a place`` () =
        forAll (
            integers () |> Domain.atLeast 0,
            integers () |> Domain.atLeast 1
        )
        |> example ( (* items *) 1, (* perPage *) 1)
        |> example ( (* items *) 2, (* perPage *) 1)
        |> check (fun items perPage ->
            let pages = Pages.count items perPage
            let places = int64 pages * int64 perPage

            Assert.True(
                places >= int64 items,
                $"{places} places for {items} items"
            ))

module LastPageTests =
    [<Fact>]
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

namespace TestFirst.RoundUp

open Proptastic.Docs.Support
open Proptastic.FSharp
open Xunit

module PagesTests =
    [<Fact; FailsOnPurpose("test-first")>]
    let ``every item has a place`` () =
        forAll (
            integers () |> Domain.atLeast 0,
            integers () |> Domain.atLeast 1
        )
        |> example ( (* items *) 1, (* perPage *) 1)
        |> example ( (* items *) 2, (* perPage *) 1)
        |> example ( (* items *) 1, (* perPage *) 2)
        |> check (fun items perPage ->
            let pages = Pages.count items perPage
            let places = int64 pages * int64 perPage

            Assert.True(
                places >= int64 items,
                $"{places} places for {items} items"
            ))

namespace TestFirst.Green

open System
open Proptastic.FSharp
open Xunit

module PagesTests =
    // snippet: fsharp-test-first-green-every-item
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
    // end snippet

    // snippet: fsharp-test-first-green-last-page
    [<Fact>]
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
    // end snippet
