- **A fuzz search of an `.Exhaustively()` property ends once every value has run.** It went on
  past the last, and failed with `ArgumentOutOfRangeException`. It now ends there and says how
  many it searched, as a search that runs out of tries does. A try that ends the process in such a
  search is written to `fuzz/crash-<hash>` by the choices it ran, which replay the value that
  crashed, as its tries aren't drawn from the seed.
