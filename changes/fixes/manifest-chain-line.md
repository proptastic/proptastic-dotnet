- **The manifest says a chain over several lines by its `ForAll(` line.** It had the line of the
  chain's `.Check(`, so `proptastic run --at` took that line and not the `ForAll(` one the
  contract names, and `proptastic example` refused to pin a counterexample in any chain over
  several lines, saying that line had no `ForAll(`. The line is now read up from the check, over
  the chain's lines that start with a `.`, to its `ForAll(`.
