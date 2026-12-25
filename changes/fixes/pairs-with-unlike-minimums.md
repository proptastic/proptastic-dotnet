- **A seed can shrink two numbers further where only their sum matters.** Shrinking moves an
  amount from one number to the next under unlike bounds too, where each is `Integers()`'s own
  value of one type, with the same most value and no value below 0, such as
  `Integers().AtLeast(0)` beside `Integers().AtLeast(1)`. A counterexample that stopped at two
  large numbers, `623409131, 1524074518` on the test-first guide's round-up step, now shrinks to
  `2, int.MaxValue`, so a rerun line printed before may now print a smaller counterexample.
