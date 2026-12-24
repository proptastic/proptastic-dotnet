- **A coverage-guided search tries what the code compares with.** fuzz's rewrite makes each
  comparison of two ints or two longs, and each string `==`, `!=` and `Equals`, keep the values
  it compared with. One changed input in three takes one of the 16 most compared, put where a
  draw would make it, so a branch that waits for a magic number or word is reached in a few
  tries, not left to chance (decision 71).
