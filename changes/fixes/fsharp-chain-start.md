- **An F# property's place is its `forAll` line.** The manifest's `at`, which `proptastic run --at`
  takes and `proptastic example` pins after, was the line of an F# pipeline's `|> check`, as only
  a C# chain's lines starting with `.` were read up to its `ForAll(`. An F# pipeline's lines
  starting with `|>` are now read up to its `forAll` the same way.
