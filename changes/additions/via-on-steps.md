- **Steps say where a pinned example came from, `.Via("issue 123")`.** `StatefulProperty` and
  `ThreadedProperty` had `.Example(…)` but no `.Via(…)`, so `proptastic example` couldn't pin a
  counterexample of steps: its line didn't compile, and it was backed out. Both now take it after an
  `.Example(…)`, as any property does, and a failure on that example says so; F#'s `via` takes
  steps too.
