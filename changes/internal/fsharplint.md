- **FSharpLint holds the F# to rule 16.** `just lint` runs FSharpLint, pinned in
  `dotnet-tools.json`, over every F# file, by the rules `fsharplint.json` sets: 25 lines to a
  body, a complexity of 10 and 4 parameters, as the C# is held, and FSharpLint's naming and
  hint rules. A body over a limit when it came is marked, recorded to split, where it is.
