- **A race through an F# ref cell in the code under test is found.** A cell's contents are a field
  of FSharp.Core's, which the build step doesn't rewrite, so `cell.Value <- cell.Value + 1` had no
  point between its read and its write, and two threads racing through it passed. Each read and
  write of a cell in the code under test, by `.Value`, `.contents`, `!`, `:=`, `incr` or `decr`, is
  now a point, as a field's is, named for the field, local or parameter holding the cell:
  `paused before it writes count at Counters.fs:8`.
