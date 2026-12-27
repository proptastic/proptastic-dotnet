- **F#'s laws, specs and stateful runs refuse where they can't find the test's
  assembly.** With no frame of the test's own on the stack, they took the process's entry
  assembly, which a host such as Unity's may not have, and passed the run a null that failed
  deeper in. They now say so: run the property from a test.
