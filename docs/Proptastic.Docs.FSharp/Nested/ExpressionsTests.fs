// The recursive guide's expressions in F#: a printer that drops the brackets a subtraction needs.
module Nested.ExpressionsTests

open Proptastic.Docs.Support
open Proptastic
open Proptastic.FSharp
open Xunit

// snippet: fsharp-nested-expressions
type Expr =
    | Num of int
    | Minus of Expr * Expr
// end snippet

// snippet: fsharp-nested-print
let rec print expr =
    match expr with
    | Minus(left, right) -> print left + " - " + print right
    | Num value -> string value
// end snippet

/// Reads what print writes, from the left, as every calculator does.
let rec parse (text: string) =
    match text.LastIndexOf(" - ", System.StringComparison.Ordinal) with
    | -1 -> Num(int text)
    | last -> Minus(parse text[.. last - 1], parse text[last + 3 ..])

// snippet: fsharp-nested-drawn
let leaf = integers () |> Domain.atLeast 0 |> Domain.atMost 99 |> Domain.map Num

/// A subtraction of two expressions, each drawn by inner.
let minus (inner: Domain<Expr>) =
    domain {
        let! left = inner
        and! right = inner
        return Minus(left, right)
    }

let expressions = recursive leaf minus
// end snippet

[<FailsOnPurpose("recursive")>]
// snippet: fsharp-nested-reads-back
[<Fact>]
let ``what is printed reads back`` () =
    forAll expressions
    |> check (fun expr -> Assert.Equal(expr, parse (print expr)))
// end snippet
