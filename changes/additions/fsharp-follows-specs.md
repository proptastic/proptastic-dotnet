- **F#'s steps follow a TLA+ spec.** `forAll counting |> follows (spec "Counter" (fun counter ->
  {| i = counter.Get() |}) within)` checks every step against the graph TLC dumped, or with none,
  by TLC traces, as C#'s `Spec` and `Follows` do; `spec ("Reserve", "specs/Reserve.dot") …`
  takes a graph at a path, and `unreachable` says why an action can't come up. A spec's state
  takes F#'s records, options and unions as C#'s. A pin that names steps notes, in F#, that
  typed pins come from steps as a union.
