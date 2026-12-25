- **`proptastic fuzz` names an input that hangs.** A search's test process watches each input it
  runs, and one that runs past a second is written to `fuzz/hang-<hash>` in proptastic's folder,
  its choices in the corpus's form, and the process ends with 3, as Java's worker does (decision
  70), so a search that met a hang ends and says which input to run again. It never watches while
  a debugger is attached, between inputs, or while a find is shrunk.
