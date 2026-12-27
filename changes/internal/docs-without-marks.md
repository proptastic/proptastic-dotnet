- **The docs' listings leave out the docs' own marks.** A failing test's listing showed
  `[Fact, FailsOnPurpose("quickstart")]` and an F# one `[<Fact; NeedsTlc>]`, attributes only the
  docs' tests have, so a reader who copied it had code that doesn't compile. `docs/csharp.json`
  now shows `[Fact]` and `[<Fact>]`. Each mark sits beside the test's `Fact`, so leaving it out
  moves no line, and a test fails on a listing that still shows one.
