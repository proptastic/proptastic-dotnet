- **`Any<T>()` and F#'s `any` end a type that holds itself through an optional or another type.**
  `Any<Tree>()`, for `record Tree(int Value, Tree? Left, Tree? Right)`, drew each child three
  times in four, so two thirds of its trees grew until the stack overflowed and took the test run
  with it; F#'s `any` overflowed on any record that held itself, through a list or an option,
  before drawing at all. Now, as in Rust and Swift, past four levels an optional member whose type
  reaches a type being drawn, directly or through another, is null, from no choice, and in F# a
  list of such a type is drawn a quarter as long each level deeper. A sum type or union whose
  records hold a type that holds only itself, as `Wood(Forest)` holds `Forest(List<Forest>)`, is
  no longer refused as having no record that ends a draw. What a seed draws changes for these
  types where a draw reaches its fifth level, for an F# union holding a list of itself, and for a
  C# list of a type that holds itself inside a record drawn deeper than the top.
