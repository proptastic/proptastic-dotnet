- **A property built and never checked is a warning, PT0013.** A chain from `ForAll(…)` that ends
  without `.Check(…)` as a statement of its own runs nothing, so its test passed whatever the code
  did. The analyzer in the package now warns of it, naming the property, and a project that treats
  warnings as errors fails to build. One kept in a variable, or returned, is checked later and
  isn't warned of.
