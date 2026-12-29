- **A pass never suggests `.Exhaustively()` where it would refuse.** Its hint, `this draws 40 ways`,
  counted as many ways as there were tries, holding each in memory, so a long run could name more
  than the 100,000 `.Exhaustively()` runs. It now counts no further than those.
