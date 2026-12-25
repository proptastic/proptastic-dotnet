# Changes

What changes from one release of proptastic's C# edition to the next, written as changes land.
The newest come first. That's the full record: a release's notes on GitHub are a few highlights,
written for it in `release-notes/`.

## Unreleased

What's merged since the last release waits in [`changes/`](changes/), one file for each entry,
until the next release gathers it here.

## 1.4.0 (2026-12-25)

### Additions

- **Region zones, in the new package `Proptastic.Zones`.** `Zones()` draws a NodaTime
  `DateTimeZone` from the contract's thirteen, UTC first, and `DateTimes().InZones(Zones())` a
  `ZonedDateTime`, a zone's transitions among its edges (decision 91). The package depends on
  NodaTime 3.3.7 or later, whose bundled tz database (2026f in 3.3.7) every zone's rules come from,
  never the system's, so a project can take a newer tz database without waiting for a release; a
  newer one may change what a seed draws in a region zone. A failure that drew a region zone names
  that version in a `tzdb` fact and its counterexample file's `tzdb=` line, and a replay under
  another version says so on a `!` line. `InZones` is provisional.
- **`Bound`, and the size words as arguments.** `Lists(Integers()).OfSize(AtLeast(1), AtMost(50))`
  and `Strings().OfLength(AtMost(8))` take `AtLeast`, `AtMost`, `GreaterThan` and `LessThan` from
  `Properties`, each a `Bound`, as the Java and Rust editions do (decision 7). Bounds with nothing
  between them are refused, the bounds shown swapped as written. `OfSize(atLeast: 1, atMost: 50)`
  still works.
- **The internet module: `IpAddresses()`, `Domains()`, `Emails()` and `Urls()`.** Static on the
  new class `Internet` in the library itself, as they need no package: `using static
  Proptastic.Internet;` (decision 94). `IpAddresses()` draws `IPAddress`es, version 4 first, its
  edges the contract's, shrinking to `0.0.0.0` and pinned as `IPAddress.Parse("0.0.0.0")`.
  `Domains()` draws RFC 1123 host names, `Emails()` addresses both RFC 5322's dot-atom and HTML
  accept, and `Urls()` `https` and `http` URLs a WHATWG parser leaves as they are, each a `string`
  shrinking to `a.com`, `a@a.com` or `https://a.com/`; `Domains(topLevel)`, `Emails(hosts)` and
  `Urls(hosts)` take the test's own. The same choices draw what Java's edition draws. Every word
  is provisional. Where a namespace named `Domains` is in scope, C# finds it before the word:
  `Internet.Domains()` always works.
- **A search `proptastic fuzz` arms is coverage-guided.** Where fuzz rewrote the code under test
  with probes, each input is a kept one's choices changed, or now and then drawn afresh, and an
  input that reaches a branch, or a branch's hit count, no input before it did is kept, so the
  search climbs into the code (decision 69). What it kept goes to `.proptastic/fuzz/`, beside the
  corpus, for the next search to start from, at most `PROPTASTIC_FUZZ_KEEP` inputs a property,
  1,000 unless said, the least useful dropped first. Its answers count the branches reached of
  those loaded.
- **A coverage-guided search tries what the code compares with.** fuzz's rewrite makes each
  comparison of two ints or two longs, and each string `==`, `!=` and `Equals`, keep the values
  it compared with. One changed input in three takes one of the 16 most compared, put where a
  draw would make it, so a branch that waits for a magic number or word is reached in a few
  tries, not left to chance (decision 71).
- **Each word's doc comment shows an example that runs.** The API reference's page for every word
  of the vocabulary, `ForAll` to `Paths`, has an example of it in use, and the build compiles and
  runs each as a test, so an example can't fall behind the library it shows.
- **`Domain(…)` combines one to six domains**, as every edition's does: `Domain(symbols, sides,
  quantities, prices, (symbol, side, quantity, price) => new Trade(…))`. It took two or three.
- **`Any<T>()` draws an abstract record as one of its records.** The records that derive from it, in
  its assembly, are its variants in the order they're declared, the first the simplest, as a sealed
  interface's are in Java and an enum's cases in Rust and Swift (decision 84). It was refused.
- **A test framework's own assumption discards a try**, as `Assume` does: xUnit v3's `Assert.Skip`,
  `SkipUnless` and `SkipWhen`, NUnit's `Assume.That` and MSTest's `Assert.Inconclusive`, inside a
  check or a step. Each skipped the whole test; Java's edition takes JUnit's `assumeTrue` the same
  way.
- **`Any<T>()` draws an abstract record that holds itself**, `record Sum(Expr Left, Expr Right) :
  Expr`: past four levels it picks only the records that end a draw, as Java's does for a sealed
  type, so every draw ends. One whose every record holds it again is refused, saying so.
- **F# has its own package, `Proptastic.FSharp`, the words as curried functions to pipe.**
  `forAll (lists (integers ())) |> example [0; 0] |> check (fun xs -> …)`, in a plain `[<Fact>]`.
  A failure names each draw by the check's parameter, and prints its counterexample and its pin
  in F#'s literals, `|> example [0; 0]`, so a pin compiles where it's pasted. A check may return
  a `bool`, false failing the try; `checkAsync` takes a `task { }` or an `async { }`;
  `domain { let! … and! … }` composes draws; `any<'T> ()` finds records, unions, options and F#'s
  collections; and a stateful property runs by `check ()`. The refinements are in `Domain`
  (`Domain.atLeast`) and the step builders in `Steps`, so neither hides FsUnit's words or your
  own. A seed draws in F# what it draws in C#. It builds for .NET Standard 2.1 too, as the core
  does.
- **proptastic builds for .NET Standard 2.1, the profile Unity compiles against.** The package
  carries the library and Proptastic.Sync for `netstandard2.1` beside `net10.0`, with the same
  words, and the same seeds draw, shrink and print the same, held by a transcript both builds
  pass. On .NET Standard 2.1, `Dates()` and `Times()` draw a `DateTime` and a `TimeSpan`, as
  there's no `DateOnly` or `TimeOnly`, and `Integers<T>()` takes any `struct`, refusing one it
  can't draw when the property runs. Zones and the build step's switch points aren't there yet.
- **A property built and never checked is a warning, PT0013.** A chain from `ForAll(…)` that ends
  without `.Check(…)` as a statement of its own, or one a test method returns, or a `Task`,
  `ValueTask` or F# `Async` of one, runs nothing, so its test passed whatever the code did. The
  analyzer in the package now warns of it, naming the property, and a project that treats
  warnings as errors fails to build. F# loads no analyzer, so for F# the package's build step
  reads the compiled tests and warns of a test returning a property, at its file and line. One
  kept in a variable, or returned by a method that isn't a test, is checked later and isn't
  warned of.
- **A Unity package, `io.proptastic`, in `unity/`.** It holds the .NET Standard 2.1 build and the
  step builder, labelled as a Roslyn analyzer. A Unity project in `unity/tests` runs the
  conformance scenarios, the step builder and the transcript both .NET builds write, in the
  editor on Mono and in a Windows player built with IL2CPP: `just unity-test` and
  `just unity-player` (unity/README.md). A Unity project, which has no `.csproj`, is found by its
  `ProjectSettings/ProjectVersion.txt`, so a failure's `↳` line and location and the corpus work
  there, and the test's line is looked for only below proptastic's own frames, as an IL2CPP
  stack goes on past where proptastic caught the failure.
- **`proptastic fuzz` names an input that hangs.** A search's test process watches each input it
  runs, and one that runs past a second is written to `fuzz/hang-<hash>` in proptastic's folder,
  its choices in the corpus's form, and the process ends with 3, as Java's worker does (decision
  70), so a search that met a hang ends and says which input to run again. A replayed input is
  named by the choices it replays, one drawn afresh by what it drew before it hung. Steps on
  threads aren't timed while their schedule runs, as one that never ends fails as stuck after 10
  seconds, which says more; nor is anything while a debugger is attached, between inputs, or while
  a find is shrunk. An input running when the process ends otherwise, as an exception no one
  caught on a thread of its own ends it, is written to `fuzz/crash-<hash>`.
- **Steps say where a pinned example came from, `.Via("issue 123")`.** `StatefulProperty` and
  `ThreadedProperty` had `.Example(…)` but no `.Via(…)`, so `proptastic example` couldn't pin a
  counterexample of steps: its line didn't compile, and it was backed out. Both now take it after an
  `.Example(…)`, as any property does, and a failure on that example says so; F#'s `via` takes
  steps too.
- **Steps on threads in Unity's editor.** The Unity package's post-processor,
  `Unity.Proptastic.CodeGen`, gives what the editor compiles switch points, as the build step does
  after `dotnet build`: each test assembly that references proptastic, and the project's
  assemblies those tests reference, which the package's editor script lists. So a lost update or a
  deadlock in plain code is found there as on .NET 10. `PROPTASTIC_NO_SWITCH_POINTS` keeps an
  assembly as compiled, and where the list can't yet be read, `PROPTASTIC_SWITCH_POINTS` asks for
  them. A player's code is never rewritten, and steps on threads say so.
- **The Unity guide's code runs in Unity.** The docs' export takes the Unity guide's snippets
  from the Unity test project, `unity/tests/Assets/Tests/EditMode/Guide`, and what its property
  printed from `unity/tests/captures`, which its tests hold an EditMode run and an IL2CPP player
  to, so the guide shows only what Unity compiled, ran and printed.
- **Zones build for .NET Standard 2.1 too.** Proptastic.Zones carries a `netstandard2.1` build
  beside `net10.0`'s, so `Zones()` and `DateTimes().InZones(…)` work where Unity compiles, with
  NodaTime's own .NET Standard build. Its tests run against that build as well.
- **Zones in Unity.** An optional Unity package, `io.proptastic.zones`, beside `io.proptastic`,
  holds Zones built for .NET Standard 2.1 and NodaTime, so `Zones()` and
  `DateTimes().InZones(…)` draw and shrink in Unity's editor and in an IL2CPP player as on .NET 10.
  It's apart so a project that doesn't want NodaTime doesn't get it.
- **`Any<T>()` draws a record's `required` members.** Each property or field marked `required` that
  its constructor doesn't take is drawn as its type says, as a positional property is, a base
  record's too, set through its `init` or `set`, given a domain of its own by `With`, and shrunk
  and printed with the rest. A pin writes them in an object initializer,
  `.Example(new Save { Name = "", Level = 0 })`, and F#'s as named arguments,
  `new Save(Name = "", Level = 0)`. A constructor marked `[SetsRequiredMembers]` is taken at its
  word: it's called as any other, and the members it sets are left as it sets them. Code built for
  .NET Standard 2.1, as Unity's is, is read the same.
- **A property that fails with no counterexample writes an event.** One that failed a health
  check, gave up, covered a `Require` label too little, left a model's outcome or a spec's action
  unreached, or failed only once its runs all ran writes `property-inconclusive`, with why, what
  it's about, its tries, seed, rerun line and whole message, so `proptastic run` counts it as
  failed rather than not run (decision 218). A refusal writes none, nor does a fuzz search.

### Changes

- **The packages read as NuGet's readers expect.** `Proptastic` and `Proptastic.Zones` carry the
  README, the licence, the docs and repository URLs and tags, step into their source through
  SourceLink, and ship a symbols package beside each.
- **A run that gave up says it as every edition does.** It gives what rejected the most tries,
  its share and count, and how many were checked: `Assume rejected 100% of them (1,001), so only 1
  was checked.` It then shows how to build values that meet the filter instead of discarding the
  rest, `ForAll(Domain(Integers(), Integers(), (a, b) => (Math.Min(a, b), Math.Max(a, b))))`, or
  F#'s `domain { … }` under F#.

### Fixes

- **A value with no source form pins the seed.** A failure on a value C# can't write, such as a
  class's, printed no pin line. It now prints `pin it: .Seed(0x5eed)  // no source form for this
  input`, as every edition does, so the failure can still be pinned.
- **A record with a computed property pins by its constructor.** A positional record such as
  `record Trade(int Quantity, int Price) { public long Total => … }` had no pin line, as its
  computed property isn't one its constructor takes. The pin is now `new Trade(3, 0)`; a record
  with a property its constructor doesn't set pins it in an object initializer,
  `new Tagged(3) { Tag = "x" }`, or, where only the record can set it, the seed.
- **A record too wide for its line closes under its name.** Broken across lines, a record's closing
  brace was a space too far in and its first line ended in a space. The brace now lines up with
  the line the record starts on, as a formatter writes it.
- **A failure's event says where it failed.** Its `location` was always null. It now holds the file
  and line of the test the failure's `↳` line names, as every edition's does, the path from the
  project's folder as the manifest's `at` is.
- **An event's fields are in Java's order.** A failure's event put `shrunk`, `flaky`, the
  counterexample, the assertion and the rendered failure before its `id`, and a pass's put
  `incomplete` and `targets` before its statistics. Each is now in the order Java's are written in,
  so a person or a tool comparing two editions' events reads them field for field.
- **A bad seed offers the test's rerun line.** `PROPTASTIC_SEED=12345` was refused with
  `PROPTASTIC_SEED=0x12345` alone. It now offers the test's whole rerun line with the seed meant,
  `PROPTASTIC_SEED=0x12345 dotnet test --filter-method '…'`, as every edition does.
- **Under xUnit v3, what a pass prints is shown.** The `.Exhaustively()` hint, an exhaustive
  pass, `PROPTASTIC_STATISTICS`'s tables, a followed model's claim and a skipped model's line went
  to the console, which xUnit v3 shows to no one; they now go to the running test's output, which
  `dotnet test --output detailed` shows. NUnit and MSTest showed them already.
- **A regex refusal names no type of proptastic's.** `Strings().Matching(…)` refused a lookaround,
  a back reference or a flag as `Proptastic.Pattern+Refusal`, a type of its own. It's now an
  `ArgumentException`, as every other refusal is, and the message is unchanged.
- **A value's own `ToString` shows a line feed as `\n`.** What can't be seen in it was already
  escaped, but a line feed, tab or carriage return as `\u000a`, `\u0009` or `\u000d`, where a
  string's text and every other edition use the contract's short escapes. It's now `\n`, `\t` and
  `\r`, in a stateful test's state too.
- **A guided search sees a byte compared with a byte.** `proptastic-cover` kept what a comparison
  compared with only where it knew the width of both sides, and it didn't know an array's byte,
  short or char, nor a value converted to one. So `bytes[at] != magic[at]` kept nothing, and a
  search had to find each byte of a header at random. It now keeps both, and finds a four-byte
  header in thousands of tries, as the Rust and Swift editions do, not hundreds of thousands.
- **A guided search tries a signed byte's value in a byte.** Code that compared a byte as an
  `sbyte` with -54 kept -54, which a byte's domain refused, so a guided search never tried 0xCA
  there and never got past it. A compared number now goes into an integer's draw read at the
  type's width as well, signed or unsigned, so -54 is a byte's 0xCA and 0xCA an `sbyte`'s -54, as
  the Rust edition reads it.
- **An `Assume` in a step skips that step, not the try.** A step whose `Assume` didn't hold failed
  the run, `Rejection: Assume rejected the input`. It's now skipped, as a step whose precondition
  doesn't hold is, and the run goes on with the next.
- **Under NUnit 5, a property fails with its one report.** NUnit 5 gives out a copy of the failed
  assertions it records, so the tries proptastic caught weren't forgotten: the test failed with
  "Multiple failures or warnings in test", every failing try and shrink listed, the property's
  report last among them. They're now forgotten from NUnit 5's own list, as from NUnit 4's.
- **The manifest says a chain over several lines by its `ForAll(` line.** It had the line of the
  chain's `.Check(`, so `proptastic run --at` took that line and not the `ForAll(` one the
  contract names, and `proptastic example` refused to pin a counterexample in any chain over
  several lines, saying that line had no `ForAll(`. The line is now read up from the check, over
  the chain's lines that start with a `.`, to its `ForAll(`.
- **Fuzz counts the branches of a project built with its PDB embedded.** `proptastic-cover` chose
  the code under test by a PDB beside it, so a referenced project with `DebugType` `embedded`, as
  Humanizer builds, was skipped: fuzz said it was coverage-guided, counting branches in no
  assembly, and searched blind. A project the tests reference, as their `deps.json` lists it, is
  now chosen when its PDB is embedded, and keeps it once rewritten; a package's isn't. The
  threads rewrite reads an embedded PDB too.
- **An xUnit v3 test under VSTest prints a rerun line VSTest takes.** xUnit's adapter starts an
  xUnit v3 test app as its own process, so it was taken for the testing platform's, and its rerun
  line gave `dotnet test` `--filter-method`, which VSTest refuses as an unknown switch. The app
  started by the adapter is now known by its runner's arguments, and the line filters by
  `FullyQualifiedName`.
- **A seed can shrink two numbers further where only their sum matters.** Shrinking moves an
  amount from one number to the next under unlike bounds too, where each is `Integers()`'s own
  value of one type, with the same most value and no value below 0, such as
  `Integers().AtLeast(0)` beside `Integers().AtLeast(1)`. A counterexample that stopped at two
  large numbers, `623409131, 1524074518` on the test-first guide's round-up step, now shrinks to
  `2, int.MaxValue`, so a rerun line printed before may now print a smaller counterexample.
- **A Godot game's runs in the engine keep their files in the game's `bin/proptastic`.** Godot
  builds a game's C# to `.godot/mono/temp/bin`, so saved counterexamples, events and the manifest
  went to `.godot/mono/temp/bin/proptastic`, a cache the editor clears and where the CLI doesn't
  look. They now go to the game's own `bin/proptastic`, with a `.gdignore` so the editor doesn't
  import them.
- **The step builder's code compiles as C# 9.** It wrote a file-scoped namespace, which C# 10
  added, so a Unity project, compiling C# 9, couldn't build a `[StepBuilder]` class. It now
  writes a namespace with braces.
- **Numbers are written the same under Mono as on .NET 10.** Unity's Mono writes a `double` with
  `"R"` in other digits, and throws reading one past `double.MaxValue`, so a seed's model JSON,
  a share's digits and a printed bound came out otherwise in a Unity test. proptastic now works
  each number's shortest round-trip digits out itself, exactly, and reads one too large as
  infinity, so every runtime writes what .NET 10 writes.
- **An item made from a part that mattered is kept.** A list of versions, each drawn with `Map` or
  `Domain` from a major and a minor number, failing for a major above 0, printed `[_]`, which says
  any version fails, when `["0.0"]` passes. A part is now left out only if its item stays the same
  with everything beside it drawn afresh too, so it prints `["1.0"]` (decision 217). Records and
  lists shown as they were drawn read as before, `Version { Major = 1, Minor = _ }`, and it never
  runs the check again, so it adds no tries.
- **`proptastic fuzz` searches code that compares on threads of its own.** What a guided search
  keeps of each input's comparisons could be written by two threads at once, and then run past its
  table: the code under test threw an `IndexOutOfRangeException` it never threw, a false
  counterexample said to be flaky, or the search itself ended with an `ArgumentOutOfRangeException`.
  Each comparison now claims its places at once, and the search reads only what the table holds.
- **A pin keeps a lone surrogate in an IL2CPP player.** IL2CPP keeps a string literal as UTF-8,
  where a lone surrogate is U+FFFD, so `.Example("\ud800")` replayed another string and could pass.
  On .NET Standard 2.1 a pin now builds each run of lone surrogates as the program runs,
  `.Example("a" + new string(new[] { (char)0xD800 }) + "b")`; the counterexample line is unchanged.
- **A project on a framework the package lacks is told so at restore.** The package's build step
  sat at the root of `buildTransitive`, which NuGet counts as fitting any framework, so a .NET
  Framework project restored Proptastic, got no library and failed on every name with CS0246. The
  build step now goes under `net10.0` and `netstandard2.1`, as the library does, and restore says
  NU1202, naming the frameworks the package has.
- **F#'s PT0013 warns of the F# package's own properties.** The build step read a test's return
  type as a property only in the core's namespace, so `[<Fact>] let sorts () = forAll (integers ())`,
  which returns `Proptastic.FSharp.Property`, built without a word and passed without a try. It
  now knows the F# package's `Property` and `StatefulProperty` too.
- **F# properties run in an IL2CPP player.** A player IL2CPP builds without file and line numbers
  names each stack frame's file `<00000000000000000000000000000000>`, and Proptastic.FSharp read
  it as a path, so every property there failed with "Illegal characters in path". It now reads
  such a frame as naming no file, as C#'s do.

### Internal

- **The API reference builds with DocFX.** `just docs` builds it from the `///` doc comments of
  `Proptastic` and `Proptastic.Zones`, and CI fails a pull request whose reference has a warning.
  It isn't published yet.
- **`proptastic-cover` rewrites the code under test for fuzz's coverage, with Mono.Cecil 0.11.6.**
  A tool `proptastic fuzz` runs on a build of its own: it adds a probe at each branch of the code
  under test, so a search counts the branches it reaches. Mono.Cecil is the tool's dependency,
  pinned exactly, and ships in the package's tools folder; a test project that references
  Proptastic never gets it.
- **Macs run each night, not on every pull request.** Pull requests, the merge queue and pushes to
  main run Linux and Windows; every system, macOS too, runs each night and by hand, and a release's
  commit must pass that full run before its tag (`scripts/full-run.sh`).
- **The docs' captures run `dotnet test` in English.** A capture finds the failure by `dotnet
  test`'s own lines, which the .NET CLI translates, so every capture failed on a machine set to
  German or Japanese. The child now runs with `DOTNET_CLI_UI_LANGUAGE=en`, whatever it inherits.
- **Conformance scenario C11, `Assume` in a step.** The contract's scenario C11 runs as a C#
  property: a step whose assumption doesn't hold is skipped, and the steps listed are those taken.
  The conformance masks take a fact stacked under its key, and the report the scenarios compare
  starts at the header after any lead, a stateful test's or a model's as well as the source line.
