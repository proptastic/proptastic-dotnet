- **A property built and never checked is a warning, PT0013.** A chain from `ForAll(…)` that ends
  without `.Check(…)` as a statement of its own, or one a test method returns, or a `Task`,
  `ValueTask` or F# `Async` of one, runs nothing, so its test passed whatever the code did. The
  analyzer in the package now warns of it, naming the property, and a project that treats
  warnings as errors fails to build. F# loads no analyzer, so for F# the package's build step
  reads the compiled tests and warns of a test returning a property, at its file and line. One
  kept in a variable, or returned by a method that isn't a test, is checked later and isn't
  warned of.
