- **`proptastic fuzz` names an input that hangs.** A search's test process watches each input it
  runs, and one that runs past a second is written to `fuzz/hang-<hash>` in proptastic's folder,
  its choices in the corpus's form, and the process ends with 3, as Java's worker does (decision
  70), so a search that met a hang ends and says which input to run again. A replayed input is
  named by the choices it replays, one drawn afresh by what it drew before it hung. Steps on
  threads aren't timed while their schedule runs, as one that never ends fails as stuck after 10
  seconds, which says more; nor is anything while a debugger is attached, between inputs, or while
  a find is shrunk. An input running when the process ends otherwise, as an exception no one
  caught on a thread of its own ends it, is written to `fuzz/crash-<hash>`.
