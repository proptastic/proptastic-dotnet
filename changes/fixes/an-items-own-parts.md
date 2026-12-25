- **An item made from a part that mattered is kept.** A list of versions, each drawn with `Map` or
  `Domain` from a major and a minor number, failing for a major above 0, printed `[_]`, which says
  any version fails, when `["0.0"]` passes. A part is now left out only if its item stays the same
  with everything beside it drawn afresh too, so it prints `["1.0"]` (decision 217). Records and
  lists shown as they were drawn read as before, `Version { Major = 1, Minor = _ }`, and it never
  runs the check again, so it adds no tries.
