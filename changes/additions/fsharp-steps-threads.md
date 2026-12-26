- **F#'s steps run on threads, await, keep values and pin as F#.** `forAll accounts |> threads 2
  |> check ()` runs steps on threads as C#'s `Threads(n)` does, with `example`, `seed`, `tries`
  and `follows (fun () -> …)` against a plain state; F#'s own `lock` is a point a schedule sees,
  and a pin reads `|> example [Steps.thread [Step("withdraw", 60L)]; …]`. `Steps.record`,
  `Steps.lock`, `Steps.thread` and `Steps.first` are C#'s `Record`, `Lock`, `Thread` and
  `First`; `Steps.stepAsync` takes a step returning a task, a `task { }` or an `async { }`;
  `Steps.handles` and `Steps.fromState` give arguments; `Step(…)` and `Handle(…)` pins compile
  as printed; and `forAll` takes steps a step builder wrote. PT0013 warns of an unchecked
  `threads` property, and the build step rewrites an F# test assembly that holds one.
