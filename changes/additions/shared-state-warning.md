- **A step that writes state every run shares is warned of, and a run on threads says why it
  failed.** A step whose lambda writes a local it captures, or a field of the test class, keeps
  state no schedule resets, so the steps answer otherwise when taken again one at a time. In C#
  that's a warning, PT0014, at the write: keep the state in the object `Steps(() => …)` makes. On
  threads, a failure where no two steps overlapped now ends: `no two of the threads' steps
  overlapped, yet run again in that order they ended otherwise: they use something outside their
  state, which every run shares, or a clock or a random number` (decision 219).
