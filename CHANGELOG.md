# Changes

What changes from one release of proptastic's C# edition to the next, written as changes land.
The newest come first. That's the full record: a release's notes on GitHub are a few highlights,
written for it in `release-notes/`.

## Unreleased

What's merged since the last release waits in [`changes/`](changes/), one file for each entry,
until the next release gathers it here. Nothing is released yet.
## 1.4.0 (2027-01-01)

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
- **F# has every refinement and argument form C# has.** `Domain.inBase64`, `Domain.urlSafe`,
  `Domain.unpadded`, `Domain.inHex`, `Domain.nonCanonical` and `Domain.inSerials` pipe as the
  rest do; `domains`, `emails` and `urls` take the test's own hosts, `emails (elements
  [ "example.com" ])`, and `paths` a profile, `paths PathProfile.Posix`, as C#'s overloads do.
  `Domain.excluding` keeps integers and dates what they were, so a bound can follow it, and on
  dates takes days of the week or what leaves a date out, `Domain.excluding (fun day -> day.Day
  = 13)`.
- **F# follows a model.** `forAll ops |> follows (lean "Counter", counts)` runs each try against
  a Lean model, and `command "python3" [ "model.py" ]` names one in any language; `lean
  ("models/lean", "counter")` takes a project and its program, and `unreachable` says why an
  outcome can't come up, as C#'s `Follows`, `Lean`, `Command` and `Unreachable` do, for one draw
  or two. F#'s values reach the model as C#'s would: an option as what it holds, a union's case
  as a variant, named as `[<JsonPropertyName>]` names it, a map as an object and a set as a set.
- **The Unity packages on each release.** A GitHub release carries `io.proptastic-X.Y.Z.tgz` and
  `io.proptastic.zones-X.Y.Z.tgz`, which Unity's Package Manager installs with **Install package
  from tarball…**, so a Unity project needs no clone to build them from. `scripts/unity.sh
  tarballs X.Y.Z` packs them from the tag.
- **F#'s steps follow a TLA+ spec.** `forAll counting |> follows (spec "Counter" (fun counter ->
  {| i = counter.Get() |}) within)` checks every step against the graph TLC dumped, or with none,
  by TLC traces, as C#'s `Spec` and `Follows` do; `spec ("Reserve", "specs/Reserve.dot") …`
  takes a graph at a path, and `unreachable` says why an action can't come up. A spec's state
  takes F#'s records, options and unions as C#'s. A pin that names steps notes, in F#, that
  typed pins come from steps as a union.
- **F#'s steps run on threads, await, keep values and pin as F#.** `forAll accounts |> threads 2
  |> check ()` runs steps on threads as C#'s `Threads(n)` does, with `example`, `seed`, `tries`
  and `follows (fun () -> …)` against a plain state; F#'s own `lock` is a point a schedule sees,
  and a pin reads `|> example [Steps.thread [Step("withdraw", 60L)]; …]`. `Steps.record`,
  `Steps.lock`, `Steps.thread` and `Steps.first` are C#'s `Record`, `Lock`, `Thread` and
  `First`; `Steps.stepAsync` takes a step returning a task, a `task { }` or an `async { }`;
  `Steps.handles` and `Steps.fromState` give arguments; `Step(…)` and `Handle(…)` pins compile
  as printed; and `forAll` takes steps a step builder wrote. PT0013 warns of an unchecked
  `threads` property, and the build step rewrites an F# test assembly that holds one.
- **A step that writes state every run shares is warned of, and a run on threads says why it
  failed.** A step whose lambda writes a local it captures, or a field of the test class, keeps
  state no schedule resets, so the steps answer otherwise when taken again one at a time. In C#
  that's a warning, PT0014, at the write: keep the state in the object `Steps(() => …)` makes. F#
  gets PT0014 from the build step, for a step function that writes a ref cell it captures, a mutable
  of the test module, a field of the test class or a static mutable. On threads, a failure where no
  two steps overlapped now ends: `no two of the threads' steps overlapped, yet run again in that
  order they ended otherwise: they use something outside their state, such as what every run shares,
  a clock, a random number or the thread they run on` (decision 219).
- **Region zones in F#.** The package `Proptastic.FSharp.Zones` spells the `zones` module's words
  as F# spells the rest, `zones ()` and `Domain.inZones`:
  `forAll (dateTimes () |> Domain.inZones (zones ()))`. It holds them apart from
  `Proptastic.FSharp`, as `Proptastic.Zones` does C#'s, so only a project that asks for zones
  takes NodaTime.
- **F#'s steps as a union pin on threads and take a precondition per case.** `Steps.thread` and
  `Steps.first` take a union's cases, as `example` does, so a failure on threads pins
  `Steps.thread [Move ("London", "NewYork", 1L)]`, which compiles and replays, and a pin by name
  on threads notes `Steps.each`. After `Steps.each`, `Steps.onlyWhen (fun state step -> …)`
  says which cases the state allows, as C#'s `.When` does after a typed step. And
  `Domain.withMember` names a union case's field by matching it,
  `<@ fun (Move (quantity = quantity)) -> quantity @>`.
- **F#'s steps as a union hold handles.** A case holds a `Handle`, drawn by
  `Domain.ofHandles accounts` as a step's argument draws one, and its step takes the value it
  names, `accounts[account]`, as C#'s typed steps take `[Handle("account")]`. A failure shows
  `var account1 = Open` then `Deposit (account1, 1)`, and pins
  `Deposit (Handle("account", 1), 1L)`; a step whose handle isn't live is skipped. A step by name
  names a union's case too, `Step("Deposit", Handle("account", 1), 1L)`, and a run that mixes
  the two pins every step by name, as an F# list holds one kind.
- **A stateful test can visit every state of a small model.** `.InEveryState(state)` takes every
  step from every state, in place of random runs, and a pass says so: `passed in every state: 90,
  the furthest 7 steps in`. The first failure takes the fewest steps there are. Say what the next
  step depends on, as a value with `Equals`, such as a record or a tuple; the test fails if that
  leaves something out, or if there are too many states to visit. `.Omnistatewise(state)` is the
  same by another name, and F# has both, `|> inEveryState` and `|> omnistatewise` (decision 223).
- **A search of every state can be given more runs.** `.InEveryState(…).Limit(1_000_000)`, or
  `|> limit 1_000_000` in F#, visits a model that 100,000 runs, the limit unless it says, don't
  cover. The failure that runs out names it.
- **A failure no pin or seed can bring back prints a replay token.** Where the input has no source
  form, or came from a saved counterexample, the corpus or a coverage-guided search, a `replay:` line
  holds the input itself: `PROPTASTIC_REPLAY=pt1_50f2b393_1_0_1_z3 dotnet test --filter …`, or
  `proptastic run --only='…' --replay=pt1_…`, in C# and F# as in every edition. It runs that one
  input, on any machine, and is refused if it's from another test or the test's domains have changed.
  Every `property-failed` event for an input has it, as `token`, and `PROPTASTIC_TOKENS=on`, or
  `proptastic run --tokens`, prints it on every one (decision 226).

### Changes

- **The packages read as NuGet's readers expect.** `Proptastic` and `Proptastic.Zones` carry the
  README, the licence, the docs and repository URLs and tags, step into their source through
  SourceLink, and ship a symbols package beside each.
- **A run that gave up says it as every edition does.** It gives what rejected the most tries,
  its share and count, and how many were checked: `Assume rejected 100% of them (1,001), so only 1
  was checked.` It then shows how to build values that meet the filter instead of discarding the
  rest, `ForAll(Domain(Integers(), Integers(), (a, b) => (Math.Min(a, b), Math.Max(a, b))))`, or
  F#'s `domain { … }` under F#.
- **Shrinking tries fewer candidates twice.** Every 500 runs, once a shrink brings its draws
  together and moves amounts between numbers, it does so on the shrinker it's in, so a candidate
  it has already run isn't run again, as in the Rust and Swift editions. The runs that saves go
  to other candidates, so a seed that ran out of budget may now shrink to a different, often
  smaller, counterexample than it did, and its run count changes.
- **Steps given as values count their cases in a stateful property's default tries.** A stateful
  property makes 500 tries for each step it can pick, and at least 1,000 (decision 185), but steps
  given as values counted as one step, so an F# union of four cases made 1,000 tries where C#'s
  four typed steps made 2,000. Their domain now counts its cases: `Any` of a sum type (an F# union,
  an abstract record's records, a nested one's included, or an enum) one for each, `Elements` the
  distinct cases among its values, `OneOf` what its parts count, and a name, filter, edges, form
  or `With` what the domain under it does; any other domain is one, and a step by name beside them
  adds one. What a seed draws is unchanged, `.Tries(n)`, `|> tries n`, `PROPTASTIC_TRIES` and the
  profiles still win, and a property on threads still makes 100.
- **`Any<T>()` counts a level each time a draw comes back into any type it's inside.** A ring of
  types, as `record Folder(Files? Files)` and `record Files(Folder? Folder)` are, was a level deeper
  only on coming back to the type the draw began with, so a folder's files nested up to nine deep,
  and a bigger ring nested deeper with each type it held. Now, as in Rust, Swift and F#, coming back
  into a record or sum type the draw is inside is a level deeper whichever it is, so a folder's files
  end six deep; a record drawn as its sum type's case isn't counted again. What a seed draws
  changes for a type that reaches itself through another, from where a draw first comes back into
  the second type; a type that holds only itself, as `Tree` does, draws as before.
- **A random run of steps keeps some of its steps, and picks among them evenly.** At a run's start,
  one run in four leaves steps out, each kept as a coin falls, so those runs take only a few kinds
  of step, and a bug that needs many of one, such as a buffer's 9th push, is found far more often
  (decision 222). Each pick is now even among the steps kept: the leaning pick favoured the first
  four declared, so a bug behind them was found later. Steps as values keep their cases the same
  way, at each step's first pick among several. A pick is still recorded as the step's place among
  them all, so pins, saved counterexamples and the corpus replay as before; but what a seed draws
  for a stateful property, on threads too, changes, so a rerun line printed before this release
  draws other steps. Other properties draw as before.
- **F# shows a step that kept a value as F# declares one.** A failure from `Proptastic.FSharp`
  showed `var account1 = open()`, C#'s declaration. It now shows `let account1 = open()`, and
  `let account1 = Branching.Open` for a union's step. An event's values list the step as every
  edition writes it, `var account1 = open()`, as before.
- **A long search of every state is far faster.** Past 100,000 runs, `.InEveryState(…)` has a run
  walk on to the next step not yet taken, in place of starting another: a shop of up to 18 gold
  takes 2.2 seconds, from 9.0, and one of up to 100 gold, 80,601 states, 38 seconds. It visits the
  same states, and a failure still takes the fewest steps (decision 225).
- **A property no longer slows down as its project grows.** Each one read every other property's
  line in `properties.json` again before it wrote its own. In a project of 300 properties, 100 tries
  of an integer take 3 ms in place of 14. A pass also finds sooner that its draws have too many
  values for `.Exhaustively()`. The same seed draws the same values.
- **A random run of steps is about six times faster.** A step is written as text, and as the source
  that pins it, only once a run fails, and an integer works out the values its draws lean to once,
  not each time: 20,000 runs of a shop take 1.2 seconds, from 7.4. The same seed draws the same
  steps.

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
- **A race through an F# ref cell in the code under test is found.** A cell's contents are a field
  of FSharp.Core's, which the build step doesn't rewrite, so `cell.Value <- cell.Value + 1` had no
  point between its read and its write, and two threads racing through it passed. Each read and
  write of a cell in the code under test, by `.Value`, `.contents`, `!`, `:=`, `incr` or `decr`, is
  now a point, as a field's is, named for the field, local or parameter holding the cell:
  `paused before it writes count at Counters.fs:8`.
- **A race in a class the test project declares is found.** The build step gave the tests' own
  assembly no point at its fields, so an unguarded `count++` in a class written beside the tests,
  rather than in a project they reference, raced on real threads yet passed every schedule. The
  tests' own classes now get a point before each read and write of a field threads may share, as
  the code under test does and as Java's agent gives the classes it's named, tests among them, in
  .NET's build step and Unity's post-processor alike. Classes that call proptastic, the test
  classes, and what the compiler writes for them, lambdas' closures and F#'s, get none. The
  contract changes with it: E22's C# text and N14's reason no longer say "none in the tests' own
  assembly". A pass that searched such a class now plays more schedules, and says so.
- **F#'s `any` cuts a union short where C#'s `Any<T>()` does.** It counted each union it drew
  inside another as a level deeper, so a union another holds, as a term holds its type, was cut to
  its cases that end a draw a level or more sooner, and drew other values than C# and the other
  editions from the same choices. It now counts the ways back into a type being drawn, as they do.
- **An F# test project's folder is the one its `.fsproj` is in.** proptastic looked only for a
  `.csproj`, so in an F# project a model command's relative path started in the build's output
  folder and the corpus went there too, or beside a `.csproj` further up. It now finds a `.fsproj`
  or a `.vbproj` as it finds a `.csproj`, so `command "dotnet" [ "models/leap/LeapYear.dll" ]`
  and `.proptastic/corpus` are from the F# project's own folder.
- **F#'s hints, refusals and suggestions name F#'s words.** A property from `Proptastic.FSharp`
  printed C#'s: `.Allow("filter", "…")`, `.Exhaustively()`, `Weighted(…), .Edges(…)`,
  `Integers().AtLeast(10).AtMost(1) has no values`, `.Threads(n)`, `Matching()`. They now read as
  F# writes them, `|> allow "filter" "…"`, `|> exhaustively`, `weighted …, |> Domain.edges …`,
  `integers () |> Domain.atLeast 10 |> Domain.atMost 1`, `|> threads n`, `Domain.matching`, a word
  C# calls with its dot following a pipe. And a pin of steps by name notes that typed pins come
  from `Steps.each` only where a union's cases could be the steps: not on threads, following a
  spec, or taking handles.
- **An F# property's place is its `forAll` line.** The manifest's `at`, which `proptastic run --at`
  takes and `proptastic example` pins after, was the line of an F# pipeline's `|> check`, as only
  a C# chain's lines starting with `.` were read up to its `ForAll(`. An F# pipeline's lines
  starting with `|>` are now read up to its `forAll` the same way.
- **The `↳` line shows F#'s statement whole.** F# places a failing call at a part of it, the right
  of a `||` or an argument on a line of its own, so the line showed `n > 1_000_000_000` for
  `Assert.True(n < 5 || n > 1_000_000_000)`; it now goes back to the statement's start. Type
  arguments with a comma, `Assert.Equal<Map<string, int>>(…)`, no longer end the statement there,
  in C# or F#; a statement over lines is joined with no space after an opening bracket or before a
  closing one, as Java's is, `Assert.True(x, y)` not `Assert.True( x, y )`; and a check returning
  false on one line with another lambda is read from `check`'s own.
- **F#'s lock in a closure is named by its field.** `lock london (fun () -> lock newYork …)` took
  the inner lock in a closure F# made, so a deadlock named it `monitor of Object`; it now names it
  `monitor of Transfers.newYork`, by the field or captured local that holds it. And a `TimeSpan`
  pins in F# as C# writes it, `TimeSpan.FromSeconds(-1.0)` or `TimeSpan.FromMilliseconds(250.0)`
  where it's whole, not `TimeSpan.FromTicks(-10000000L)`.
- **F#'s steps as a union follow a spec.** Steps from `Steps.each` were each the one action
  `step`, so a spec never allowed them; each now follows as the action its case names, its fields
  the action's arguments, `Increment` as `increment()`, and a pin by name notes `Steps.each` there
  too. And `recursive leaf (fun inner -> …)` compiles: the form is found by what comes first, so
  F# reads the lambda before settling it.
- **Steps as an F# union draw as fast as typed steps.** Each step drawn was spelled for a failure
  as it was drawn, by F#'s reflection, asked again for every value, and by the union's own
  `ToString`: drawing a property's first 100 tries took five times as long as its C# twin's, and
  on a busy machine went over a second, so a pass printed a `slow` warning. F#'s reflection is
  asked once for each type, and a step's form for an event is spelled only when an event shows it.
- **Steps as records pinned on threads compile.** A failure of steps as records run on threads
  printed `.Example(Thread(new Withdrawal(1L)), Thread(new Withdrawal(100L)))`, which didn't
  compile, as `Thread(…)` and `First(…)` took only `Step(…)`s. They now take the records too, as
  `.Example(…)` does on one thread, so the pin replays.
- **A failure's event says a step as it was drawn.** A step as a value spelled its form for an
  event only when the event read it, after the steps had run, so a step that changed its own value,
  a class with a setter, showed it changed. Only a value that can't change, an F# union or record,
  a C# record of init-only members, a string or a number, is spelled late now; any other is
  spelled as it's drawn.
- **`Any<T>()` draws a dictionary whose key type is nullable.** `Any<Dictionary<int?, string>>()`
  drew a null key now and then, and the run failed on proptastic's own `ArgumentNullException`. Its
  keys are now drawn as the underlying type's, `int` for `int?`, as a dictionary holds no null key.
- **F#'s laws, specs and stateful runs refuse where they can't find the test's
  assembly.** With no frame of the test's own on the stack, they took the process's entry
  assembly, which a host such as Unity's may not have, and passed the run a null that failed
  deeper in. They now say so: run the property from a test.
- **The Proptastic package carries Mono.Cecil's licence notice.** `tools/cover` ships Mono.Cecil
  beside `proptastic-cover`, and its MIT licence asks that its notice go with it:
  `tools/cover/THIRD-PARTY-NOTICES.txt` now does.
- **`Any<T>()` and F#'s `any` end a type that holds itself through an optional or another type.**
  `Any<Tree>()`, for `record Tree(int Value, Tree? Left, Tree? Right)`, drew each child three
  times in four, so two thirds of its trees grew until the stack overflowed and took the test run
  with it; F#'s `any` overflowed on any record that held itself, through a list or an option,
  before drawing at all. Now, as in Rust and Swift, past four levels an optional member whose type
  reaches a type being drawn, directly or through another, is null, from no choice, and in F# a
  list of such a type is drawn a quarter as long each level deeper. A sum type or union whose
  records hold a type that holds only itself, as `Wood(Forest)` holds `Forest(List<Forest>)`, is
  no longer refused as having no record that ends a draw. What a seed draws changes for these
  types where a draw reaches its fifth level, and for an F# union that holds a list of itself.
- **A fuzz search of an `.Exhaustively()` property searches it as it would without the word.** It
  ran every value and then went on past the last, failing with `ArgumentOutOfRangeException`. A
  search now ignores `.Exhaustively()` and draws its inputs as for any property, as every edition's
  does (decision 223). A try that ends the process in a search is written to `fuzz/crash-<hash>` by
  the choices it ran, which replay the value that crashed.
- **A pin of a collection compiles in Unity.** Unity compiles a project's tests as C# 9, which has
  no collection expression, so `.Example([100])` didn't compile there. On .NET Standard 2.1, the
  build Unity uses, a pin now writes an array as `new int[] { 1, 2 }`, a byte string as
  `new byte[] { 0xCA, 0xFE }`, and another collection as an initializer of its own type,
  `new List<int> { 100 }`, or `new List<int>()` for none. A collection of a type C# 9 can't make
  that way, such as a `ReadOnlyCollection<int>`, pins by its seed. The counterexample line, and
  .NET 10's pins, are as they were.
- **F#'s "no domain for" refusal names F#'s words.** It said
  `oneOf (Any<…>()) … its records, or for another, Domain(source => …)`, half C#. It now says
  `oneOf [ any<…> (); … ] its records, or for another, Domain.ofSource (fun source -> …)`, as F#
  calls them, and `OneOf(…) needs at least one domain` reads `oneOf [ … ]` too.
- **`.InEveryState(…)` no longer passes a model whose last allowed run showed it wrong.** Where the
  runs `.Limit(n)` allows ran out just as two runs to one state were seen to go on differently, the
  test passed. It now fails, showing the two.
- **A pass never suggests `.Exhaustively()` where it would refuse.** Its hint, `this draws 40 ways`,
  counted as many ways as there were tries, holding each in memory, so a long run could name more
  than the 100,000 `.Exhaustively()` runs. It now counts no further than those.
- **A stateful test's pass gives no such hint, and holds little memory.** Steps have no
  `.Exhaustively()`, but a pass counted their runs all the same, and held them: 2.5 GB after
  1,000,000 tries of one test, and twice the time.
- **Date-times and instants shrink past midnight.** A check that fails from part way through a day,
  such as `Instants()` saved as 32-bit seconds, which breaks at 2038-01-19T03:14:08Z, stopped
  shrinking at the next midnight, 2038-01-20T00:00:00Z. It now goes on to the earliest time that
  fails, in `DateTimes()`, `Instants()`, `.InZones(…)` and `.InSerials(…)`. What a seed draws is
  unchanged, and saved counterexamples and replay tokens bring back the same input.

### Internal

- **The API reference builds with DocFX.** `just docs` builds it from the `///` doc comments of
  `Proptastic` and `Proptastic.Zones`, and CI fails a pull request whose reference has a warning.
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
- **The shrinking challenge runs in C# and in F#.** Its 13 checks, as Java, Rust and Swift run
  them, each run as a test runs a property: every seed's failure must end at the smallest answer,
  50 seeds in each test run and against the .NET Standard 2.1 build, and `just challenge` measures
  1,000, with the runs each shrink took. From seeds 1,001 to 2,000 every check ends at the
  smallest answer from every seed, in both.
- **The evaluating shrinking benchmark runs in C# and in F#.** Rust's port of its four programs,
  search trees, red-black trees, lambda terms and System F, with the same 167 tasks, the same ways
  of drawing, the same distance and the same answers, F#'s drawn with F#'s words. A test run
  shrinks one seed of every few tasks, against the .NET Standard 2.1 build too, and `just
  evaluating` measures 20 seeds a task and prints the docs' table for each. F# ends every failure
  where C# does, and both where Rust does but two, each as far from a smallest as Rust's.
- **The docs' export has proptastic.io's bill and calendar, in C# and F#, and outputs in colour.**
  `docs/csharp.json` gains the site's snippets, a bill that loses its leftover cents and the
  calendar that forgets every 400th year, each compiled and run, and under `coloured` what a
  terminal 80 columns wide shows of a capture, its escapes kept. `just capture-fixed` runs the
  fixed bill through the proptastic command for C#, and through `dotnet test` for F#, which the
  command can't run yet.
- **The docs' F# is a twin of each C# sample.** Each snippet and capture the docs site shows for
  C# has an F# twin in `docs/csharp.json`, named as the C#'s with `fsharp-` before a snippet's
  name and `fsharp/` before a capture's, so the site can show F# as a tab of its own. Each is the
  same example, with the same fault and counterexample, written as F# writes it, and its capture
  is from a real run.
- **The shrink traces are pinned with the contract.** `scripts/pin-contract.sh` copies each trace
  the tests follow from proptastic's test resources at the pinned commit and writes its SHA-256 to
  `contract/pin.json`, and a test fails a copy that isn't the file the pin names, until the
  contract carries the traces itself.
- **A coloured capture says what its plain one does.** The docs' coloured captures ran 80 columns
  wide and their plain twins as wide as they liked, so the concurrency guide's two wrapped apart.
  A coloured capture's plain run is now 80 columns too, as are the concurrency guide's others,
  and a test fails where a coloured capture, its escapes taken out, isn't its plain one.
- **CI tests the docs in a job of their own.** Each system runs `check`, the format, the analyzers,
  the hooks and the library's tests (`just ci-library`), beside `docs`, the docs' tests (`just
  ci-docs`), as the docs' tests take as long as the rest together and one job running both came
  within two minutes of its timeout on Windows. `Proptastic.Library.slnf` and
  `Proptastic.Docs.slnf` split the solution, and `lint` checks each project is in one of them.
- **A busy machine can't give a page a `slow` warning.** A pass's capture with no `slow` warning
  leaves out one the run printed now, as how long drawing took differs from run to run; a page
  that shows the warning still holds the run to it.
- **`just lint` checks the F# format again.** Fantomas fell out of `just fmt` and `just lint` when
  the Unity package came, so five F# files drifted unchecked. Both run it again, over every
  folder, so a new F# project is formatted without being listed.
- **Each `!` and `#pragma warning disable` in `src` says why.** The repository's own analyzers,
  `src/Proptastic.Shape`, fail the build on a null-forgiving `!` (PTR001) or a pragma (PTR002)
  with no comment saying why. Of the 216 `!` in `src`, 33 are left, each with its reason; the
  rest are proved by a pattern, a guard or a nullable attribute.
- **CI holds the tests' coverage of `src` to a floor.** `just coverage` measures what the library's
  tests cover of `src`, C# and F#, leaving out code a generator wrote, into `artifacts/coverage`,
  and `just coverage check`, which CI runs on Linux, fails below line 88% or branch 81%, where the
  code was when they were set.
- **F#'s opt-in warnings fail the build.** The F# compiler leaves some of its warnings off unless
  asked for: a value nothing reads, a doc comment naming a parameter there isn't, the old index
  syntax and others. `Directory.Build.props` turns on those worth having, as errors, and says why
  each of the rest stays off. They found two of the reference's doc comments naming parameters
  that don't exist, and a parameter of the F# speller nothing read.
- **A package with a known vulnerability fails the build.** NuGet's audit, every package direct
  or transitive at any severity, is an error in each restore, and `just audit`, which CI runs,
  lists any in the library, its tests, the docs and the framework samples. There are none.
- **FSharpLint holds the F# to rule 16.** `just lint` runs FSharpLint, pinned in
  `dotnet-tools.json`, over every F# file, by the rules `fsharplint.json` sets: 25 lines to a
  body, a complexity of 10 and 4 parameters, as the C# is held, and FSharpLint's naming and
  hint rules. A body over a limit when it came is marked, recorded to split, where it is.
- **Every package comes from nuget.org alone.** `nuget.config` clears every other source and maps
  each package to nuget.org, so a source a machine or a runner adds can't supply one in its place.
- **An F# file is held to 500 lines.** FSharpLint's `maxLinesInFile` is on at 500, as Swift holds
  its files; every C# file in `src` is already within it. `Properties.fs`, `Speaking.fs` and
  `UnionStepsTests.fs`, the three over it, were split by concern first.
- **Proptastic.Zones is mutation tested each night.** `just mutate` runs Stryker.NET 5.2.0 on
  `Proptastic.Zones` against the library's tests, on the Microsoft Testing Platform, into
  `artifacts/mutation`; the nightly mutation workflow runs it and keeps the report. No score fails
  it yet. Its first run found tests missing for a transition's edges at a range's ends, for the
  null guards and for a fixed zone west of Greenwich, which now have them.
- **F#'s exceptions to rule 16 are named.** A table of data is held to 25 lines, split by kind
  where that reads better, so the conformance scenarios and the shared shrinks are now lists by
  kind; only the parameters F#'s compiler requires, an SRTP witness and `and!`'s
  `MergeSources5` and `MergeSources6`, join the typed arities past 4, and `listed`'s brackets
  are a type of their own.
- **A release's tag publishes the API reference.** `.github/workflows/reference.yml` builds it with
  DocFX as `just docs` does, adds it to the `gh-pages` branch as `X.Y.Z/`, beside every earlier
  release's, with an index of them and `latest/`, and fails until
  https://proptastic.github.io/proptastic-dotnet/X.Y.Z/ serves, as the contract's D7 asks. A dry
  run stages the site as an artifact and pushes nothing. `just docs` builds the source generators
  first, so it passes on a fresh clone.
- **The quickstart's failures are captured from the file as the page has you type it.** They ran
  from the docs' own copies, with snippet markers and comments of their own, so a capture named
  `SortTests.cs:24` where a reader's file has the line at 16. The docs' tests now write
  `docs/SortingFirst` and `docs/SortingPinned`, and their F# twins, from the snippets the page
  joins, line for line, and capture from there.
- **The docs' listings leave out the docs' own marks.** A failing test's listing showed
  `[Fact, FailsOnPurpose("quickstart")]` and an F# one `[<Fact; NeedsTlc>]`, attributes only the
  docs' tests have, so a reader who copied it had code that doesn't compile. `docs/csharp.json`
  now shows `[Fact]` and `[<Fact>]`. Each mark sits beside the test's `Fact`, so leaving it out
  moves no line, and a test fails on a listing that still shows one.
- **The C# async listings show the `Shelves` they call.** `Shelves.AStockedShelf()` was called
  with no `Shelves` in sight. Each listing that adds to it now shows it whole, as
  `public static partial class Shelves { … }`, so the first shows the class and `Amounts()`, and
  each copies and compiles on its own.
- **The deadlock guide's `Books` compares what it holds, in C# and F#.** It had no `Equals`, so
  the books the threads left weren't compared with some order of the moves, one at a time: the
  pass's "each fits an order of its steps" checked only what each move returned. Both now compare
  the two books' positions, and their listings show it.
- **The payment guide's retries say how many where they're made.** `pay` and `payOnce` compared
  with `tries` in F# and `Tries` in C#, a constant the listing didn't show. Each now says
  `tried < 3` or `tries < 3`, and its comment says "up to three tries".
- **F#'s test-first failure says which value didn't matter, as the page says.** At `0x5eed` the F#
  test's first try was already 1 item, 1 to a page, so nothing shrank, and a failure shrinking
  left alone isn't explained: no `fails for any: perPage`. Its capture now runs at `0x1`, whose
  first try shrinks to the same input.
- **F#'s listings show the module each name is called through.** The first listing of `Cells`,
  `Bank`, `TransferDesk` and `Stamps` on a page now starts at its `module` line, and the stateful
  guide's first steps show the `Drawn` module they draw from.
- **`just bench` times a property's run.** It runs the scenarios every edition of proptastic times by
  the same names, each in a process of its own, and prints its first check and the median of those
  after it. `just bench list` picks some, `just bench fsharp` runs F#'s and `--slow` adds those that
  take minutes.
