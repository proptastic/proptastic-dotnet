- **`Any<T>()` ends a record that may hold itself more than once.** `Any<Tree>()`, for a
  `record Tree(int Value, Tree? Left, Tree? Right)`, drew each child three times in four, so two
  thirds of its trees grew until the stack overflowed and took the test run with it. Past four
  levels a record's nullable member of its own type is now null, as a sum type past four levels
  draws only records that end. What a seed draws changes for such a record,
  `Chain(int Value, Chain? Next)` too, where a draw reached its fifth level.
