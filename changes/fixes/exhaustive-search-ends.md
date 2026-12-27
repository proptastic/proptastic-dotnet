- **A fuzz search of an `.Exhaustively()` property searches it as it would without the word.** It
  ran every value and then went on past the last, failing with `ArgumentOutOfRangeException`. A
  search now ignores `.Exhaustively()` and draws its inputs as for any property, as every edition's
  does (decision 223). A try that ends the process in a search is written to `fuzz/crash-<hash>` by
  the choices it ran, which replay the value that crashed.
