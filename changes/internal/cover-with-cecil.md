- **`proptastic-cover` rewrites the code under test for fuzz's coverage, with Mono.Cecil 0.11.6.**
  A tool `proptastic fuzz` runs on a build of its own: it adds a probe at each branch of the code
  under test, so a search counts the branches it reaches. Mono.Cecil is the tool's dependency,
  pinned exactly, and ships in the package's tools folder; a test project that references
  Proptastic never gets it.
