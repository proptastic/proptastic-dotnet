- **A search of every state can be given more runs.** `.InEveryState(…).Limit(1_000_000)`, or
  `|> limit 1_000_000` in F#, visits a model that 100,000 runs, the limit unless it says, don't
  cover. The failure that runs out names it.
