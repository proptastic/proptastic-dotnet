- **`Bound`, and the size words as arguments.** `Lists(Integers()).OfSize(AtLeast(1), AtMost(50))`
  and `Strings().OfLength(AtMost(8))` take `AtLeast`, `AtMost`, `GreaterThan` and `LessThan` from
  `Properties`, each a `Bound`, as the Java and Rust editions do (decision 7). Bounds with nothing
  between them are refused, the bounds shown swapped as written. `OfSize(atLeast: 1, atMost: 50)`
  still works.
