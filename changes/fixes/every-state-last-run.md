- **`.InEveryState(…)` no longer passes a model whose last allowed run showed it wrong.** Where the
  runs `.Limit(n)` allows ran out just as two runs to one state were seen to go on differently, the
  test passed. It now fails, showing the two.
