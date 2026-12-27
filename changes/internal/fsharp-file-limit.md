- **An F# file is held to 500 lines.** FSharpLint's `maxLinesInFile` is on at 500, as Swift holds
  its files; every C# file in `src` is already within it. `Properties.fs`, `Speaking.fs` and
  `UnionStepsTests.fs`, the three over it, were split by concern first.
