- **A race in a class the test project declares is found.** The build step gave the tests' own
  assembly no point at its fields, so an unguarded `count++` in a class written beside the tests,
  rather than in a project they reference, raced on real threads yet passed every schedule. The
  tests' own classes now get a point before each read and write of a field threads may share, as
  the code under test does and as Java's agent gives the classes it's named, tests among them, in
  .NET's build step and Unity's post-processor alike. Classes that call proptastic, the test
  classes, and what the compiler writes for them, lambdas' closures and F#'s, get none. The
  contract changes with it: E22's C# text and N14's reason no longer say "none in the tests' own
  assembly". A pass that searched such a class now plays more schedules, and says so.
