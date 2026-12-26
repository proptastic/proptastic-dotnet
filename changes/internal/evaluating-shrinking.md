- **The evaluating shrinking benchmark runs in C# and in F#.** Rust's port of its four programs,
  search trees, red-black trees, lambda terms and System F, with the same 167 tasks, the same ways
  of drawing, the same distance and the same answers, F#'s drawn with F#'s words. A test run
  shrinks one seed of every few tasks, against the .NET Standard 2.1 build too, and `just
  evaluating` measures 20 seeds a task and prints the docs' table for each. F# ends every failure
  where C# does, and both where Rust does but three, which spend the budget a few runs sooner.
