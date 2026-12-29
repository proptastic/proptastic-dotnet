- **A long search of every state is far faster.** Past 100,000 runs, `.InEveryState(…)` has a run
  walk on to the next step not yet taken, in place of starting another: a shop of up to 18 gold
  takes 2.2 seconds, from 9.0, and one of up to 100 gold, 80,601 states, 38 seconds. It visits the
  same states, and a failure still takes the fewest steps (decision 225).
