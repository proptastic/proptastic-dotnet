- **Under xUnit v3, what a pass prints is shown.** The `.Exhaustively()` hint, an exhaustive
  pass, `PROPTASTIC_STATISTICS`'s tables, a followed model's claim and a skipped model's line went
  to the console, which xUnit v3 shows to no one; they now go to the running test's output, which
  `dotnet test --output detailed` shows. NUnit and MSTest showed them already.
