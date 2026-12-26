// The errors reference in F#: each mistake the library refuses, with what it says.
[<Proptastic.Docs.Support.FailsOnPurpose("errors")>]
module Errors.ErrorsTests

open Proptastic.Docs.Support
open Proptastic.FSharp
open Xunit

// snippet: fsharp-error-bounds
[<Fact>]
let ``a quantity is positive`` () =
    let lots = integers () |> Domain.atLeast 10 |> Domain.atMost 1
    forAll lots |> check (fun lot -> lot > 0)
// end snippet

// snippet: fsharp-error-regex
[<Fact>]
let ``a code is not a word`` () =
    forAll (strings () |> Domain.matching "(?!word)[a-z]{4}")
    |> check (fun code -> code <> "word")
// end snippet

// The page shows allow, so its check passes whatever is drawn: a length is never under 0.
// fsharplint:disable Hints
// snippet: fsharp-error-allow
[<Fact>]
let ``a list is allowed to be long`` () =
    forAll (lists (integers ()))
    |> allow "size" "long lists are the point"
    |> check (fun numbers -> List.length numbers >= 0)
// end snippet
// fsharplint:enable Hints

// snippet: fsharp-error-any
[<Fact>]
let ``anything at all`` () =
    forAll (any<obj>()) |> check (fun thing -> not (isNull thing))
// end snippet

// snippet: fsharp-error-threads
[<Fact>]
let ``many hands on one list`` () =
    let adds =
        steps ResizeArray<int> |> Steps.step "add" () (fun list -> list.Add 1)

    forAll adds |> threads 16 |> check ()
// end snippet
