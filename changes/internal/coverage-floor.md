- **CI holds the tests' coverage of `src` to a floor.** `just coverage` measures what the library's
  tests cover of `src`, C# and F#, into `artifacts/coverage`, and `just coverage check`, which CI
  runs on Linux, fails below line 84% or branch 79%, where the code was when they were set.
