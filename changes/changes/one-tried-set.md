- **Shrinking tries fewer candidates twice.** Every 500 runs, once a shrink brings its draws
  together and moves amounts between numbers, it does so on the shrinker it's in, so a candidate
  it has already run isn't run again, as in the Rust and Swift editions. The runs that saves go
  to other candidates, so a seed that ran out of budget may now shrink to a different, often
  smaller, counterexample than it did, and its run count changes.
