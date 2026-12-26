- **F#'s hints, refusals and suggestions name F#'s words.** A property from `Proptastic.FSharp`
  printed C#'s: `.Allow("filter", "…")`, `.Exhaustively()`, `Weighted(…), .Edges(…)`,
  `Integers().AtLeast(10).AtMost(1) has no values`, `.Threads(n)`, `Matching()`. They now read as
  F# writes them, `|> allow "filter" "…"`, `|> exhaustively`, `weighted …, |> Domain.edges …`,
  `integers () |> Domain.atLeast 10 |> Domain.atMost 1`, `|> threads n`, `Domain.matching`, a word
  C# calls with its dot following a pipe. And a pin of steps by name notes that typed pins come
  from `Steps.each` only where a union's cases could be the steps: not on threads, following a
  spec, or taking handles.
