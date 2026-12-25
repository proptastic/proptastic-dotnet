- **F# has its own package, `Proptastic.FSharp`, the words as curried functions to pipe.**
  `forAll (lists (integers ())) |> example [0; 0] |> check (fun xs -> …)`, in a plain `[<Fact>]`.
  A failure names each draw by the check's parameter, and prints its counterexample and its pin
  in F#'s literals, `|> example [0; 0]`, so a pin compiles where it's pasted. A check may return
  a `bool`, false failing the try; `checkAsync` takes a `task { }` or an `async { }`;
  `domain { let! … and! … }` composes draws; `any<'T> ()` finds records, unions, options and F#'s
  collections; and a stateful property runs by `check ()`. The refinements are in `Domain`
  (`Domain.atLeast`) and the step builders in `Steps`, so neither hides FsUnit's words or your
  own. A seed draws in F# what it draws in C#. It builds for .NET Standard 2.1 too, as the core
  does.
