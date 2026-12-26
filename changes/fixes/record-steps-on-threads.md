- **Steps as records pinned on threads compile.** A failure of steps as records run on threads
  printed `.Example(Thread(new Withdrawal(1L)), Thread(new Withdrawal(100L)))`, which didn't
  compile, as `Thread(…)` and `First(…)` took only `Step(…)`s. They now take the records too, as
  `.Example(…)` does on one thread, so the pin replays.
