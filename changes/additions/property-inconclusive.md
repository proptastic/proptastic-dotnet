- **A property that fails with no counterexample writes an event.** One that failed a health
  check, gave up, covered a `Require` label too little, left a model's outcome or a spec's action
  unreached, or failed only once its runs all ran writes `property-inconclusive`, with why, what
  it's about, its tries, seed, rerun line and whole message, so `proptastic run` counts it as
  failed rather than not run (decision 218). A refusal writes none, nor does a fuzz search.
