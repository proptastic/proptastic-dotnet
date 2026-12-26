- **F#'s steps as a union follow a spec.** Steps from `Steps.each` were each the one action
  `step`, so a spec never allowed them; each now follows as the action its case names, its fields
  the action's arguments, `Increment` as `increment()`, and a pin by name notes `Steps.each` there
  too. And `recursive leaf (fun inner -> …)` compiles: the form is found by what comes first, so
  F# reads the lambda before settling it.
