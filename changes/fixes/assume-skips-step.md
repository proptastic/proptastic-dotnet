- **An `Assume` in a step skips that step, not the try.** A step whose `Assume` didn't hold failed
  the run, `Rejection: Assume rejected the input`. It's now skipped, as a step whose precondition
  doesn't hold is, and the run goes on with the next.
