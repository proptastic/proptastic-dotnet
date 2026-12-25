- **A run that gave up says it as every edition does.** It gives what rejected the most tries,
  its share and count, and how many were checked: `Assume rejected 100% of them (1,001), so only 1
  was checked.` It then shows how to build values that meet the filter instead of discarding the
  rest, `ForAll(Domain(Integers(), Integers(), (a, b) => (Math.Min(a, b), Math.Max(a, b))))`, or
  F#'s `domain { … }` under F#.
