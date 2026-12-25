- **A test framework's own assumption discards a try**, as `Assume` does: xUnit v3's `Assert.Skip`,
  `SkipUnless` and `SkipWhen`, NUnit's `Assume.That` and MSTest's `Assert.Inconclusive`, inside a
  check or a step. Each skipped the whole test; Java's edition takes JUnit's `assumeTrue` the same
  way.
