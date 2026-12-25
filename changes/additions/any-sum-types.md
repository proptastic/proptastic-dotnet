- **`Any<T>()` draws an abstract record as one of its records.** The records that derive from it, in
  its assembly, are its variants in the order they're declared, the first the simplest, as a sealed
  interface's are in Java and an enum's cases in Rust and Swift (decision 84). It was refused.
