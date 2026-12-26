- **CI holds the tests' coverage of `src` to a floor.** `just coverage` measures what the library's
  tests cover of `src`, C# and F#, leaving out code a generator wrote, into `artifacts/coverage`,
  and `just coverage check`, which CI runs on Linux, fails below line 87% or branch 81%, where the
  code was when they were set.
