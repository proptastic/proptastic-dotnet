- **Fuzz counts the branches of a project built with its PDB embedded.** `proptastic-cover` chose
  the code under test by a PDB beside it, so a referenced project with `DebugType` `embedded`, as
  Humanizer builds, was skipped: fuzz said it was coverage-guided, counting branches in no
  assembly, and searched blind. A project the tests reference, as their `deps.json` lists it, is
  now chosen when its PDB is embedded, and keeps it once rewritten; a package's isn't. The
  threads rewrite reads an embedded PDB too.
