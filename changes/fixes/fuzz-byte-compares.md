- **A guided search sees a byte compared with a byte.** `proptastic-cover` kept what a comparison
  compared with only where it knew the width of both sides, and it didn't know an array's byte,
  short or char, nor a value converted to one. So `bytes[at] != magic[at]` kept nothing, and a
  search had to find each byte of a header at random. It now keeps both, and finds a four-byte
  header in thousands of tries, as the Rust and Swift editions do, not hundreds of thousands.
