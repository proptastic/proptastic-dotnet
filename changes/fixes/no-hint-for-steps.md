- **A stateful test's pass gives no such hint, and holds little memory.** Steps have no
  `.Exhaustively()`, but a pass counted their runs all the same, and held them: 2.5 GB after
  1,000,000 tries of one test, and twice the time.
