- **A stateful test can visit every state of a small model.** `.InEveryState(state)` takes every
  step from every state, in place of random runs, and a pass says so: `passed in every state: 90,
  the furthest 7 steps in`. The first failure takes the fewest steps there are. Say what the next
  step depends on, as a value with `Equals`, such as a record or a tuple; the test fails if that
  leaves something out, or if there are too many states to visit. `.Omnistatewise(state)` is the
  same by another name, and F# has both, `|> inEveryState` and `|> omnistatewise` (decision 223).
