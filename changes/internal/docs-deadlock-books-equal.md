- **The deadlock guide's `Books` compares what it holds, in C# and F#.** It had no `Equals`, so
  the books the threads left weren't compared with some order of the moves, one at a time: the
  pass's "each fits an order of its steps" checked only what each move returned. Both now compare
  the two books' positions, and their listings show it.
