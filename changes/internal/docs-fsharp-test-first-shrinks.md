- **F#'s test-first failure says which value didn't matter, as the page says.** At `0x5eed` the F#
  test's first try was already 1 item, 1 to a page, so nothing shrank, and a failure shrinking
  left alone isn't explained: no `fails for any: perPage`. Its capture now runs at `0x1`, whose
  first try shrinks to the same input.
