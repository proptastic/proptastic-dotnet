# The C# corpus (CV1)

CV1 is the release-train gate for the C# edition. Properties were written, as a user would write
them, on six public .NET projects and one Godot game. The library and the CLI were then run over
them. Each surprise became a fixture, and then a fix or an issue. It mirrors the Rust edition's
RV1 (proptastic-rs, `spikes/rust-corpus.md`). It was run on 25 December 2026, on Linux (WSL2),
against proptastic-dotnet `main` at cb54bec and the CLI built from proptastic-rs `main` at
db51e76. Each fix below was rebuilt in as it was made.

## The projects

Each project was cloned at a pinned tag, outside any repository. Proptastic was added by project
reference to a local proptastic-dotnet checkout. Each test project was retargeted to `net10.0`
alone, because the library targets only `net10.0`. The changes stayed in the scratch copies, and
nothing went to the projects' own repositories. None of them uses another property-testing
library.

| Project | Tag | Licence | Shape and framework | What it exercised | Properties |
|---|---|---|---|---|---|
| Humanizer | v3.0.10 | MIT | a formatter; xUnit v3 3.1.0 on the testing platform (MTP) | `Edges`, `Example`, `Classify`, `Any<record>().With`, `FlatMap` over `Matching`, a planted failure, the whole `example` cycle, `fuzz` | 7 |
| Markdig | 1.8.0 | BSD-2 | a parser; NUnit 5.0.0 on VSTest | a `Domain` of pipelines `WrittenAs`, `OneOf`, `Bytes`, `Classify`, a planted failure | 6 |
| NodaTime | 3.3.0 | Apache-2.0 | dates; a multi-project solution, NUnit 4.4.0 on VSTest | `WrittenAs` of `new LocalDate(…)`, `Assume`, time zones, `Follows` a Python model process, a planted failure | 6 |
| CommunityToolkit/dotnet | v8.4.2 | MIT | collections and buffers; multi-project, MSTest 4.0.1 on VSTest | a `[StepBuilder]` model of `ArrayPoolBufferWriter` with an invariant, nested `FlatMap`, `Matching`, a planted invariant | 6 |
| BitFaster.Caching | v2.6.1 | MIT | a concurrent cache; xUnit v2 | `Steps` with `StepAsync`, `Threads(2).Follows(…)` a dictionary, `Classify`, a planted read-then-write race found inside the library's own code | 4 |
| dotnet-outdated | v4.9.0 | MIT | a CLI app with a library; xUnit v2 | `CheckAsync` over a fake NuGet feed, `Matching` package names, `Recursive` conditions, a planted failure | 5 |
| Chickensoft GameDemo | 3.6.0 | MIT | a Godot 4 game (Godot.NET.Sdk 4.7.1); xUnit v3 on VSTest, and GoDotTest in the engine | the game's flow (a LogicBlocks state machine) against its diagram, coin collection as steps, save-data round trips, Godot's maths, properties inside the engine, a planted failure | 7 + 2 in the engine |

The properties, briefly:

- **Humanizer.** A Roman numeral reads back as its number, with `Edges` and an example. Truncation
  fits the length it was given, for every `TruncateFrom`. An ordinal's suffix follows the English
  rule. A byte size reads back within its rounding. Pascalized words humanize back. A metric
  string reads back after rounding. Planted: a numeral is at most four letters long, which shrinks
  to 18.
- **Markdig.** Any text renders to HTML under any pipeline. Any bytes, read as UTF-8, render too.
  A document parsed with trivia renders back to its text. A heading renders at its level.
  `Normalize` is idempotent. Planted: plain text keeps the words, which shrinks to `"#"`.
- **NodaTime.** An ISO date reads back. Adding days and then taking them away gives the same day.
  The period between two dates leads from one to the other. An instant keeps its zoned time in
  every tzdb zone. The leap-year rule follows a Python model, `models/leap.py`, through
  `Follows(Command("python3", …))`. Planted: a month later is 30 or 31 days later, which shrinks
  to 30 January 2001.
- **CommunityToolkit.** `ArrayPoolBufferWriter` acts as a `List<int>` over typed `Write` and
  `Clear` steps. A `MemoryOwner` slice has its length. `StringPool` gives one instance for equal
  text. `Span2D` reads row-major. `Tokenize` splits as `string.Split` does. Planted: an invariant
  that the writer stays under 21 items, which shrinks to one `Write` of 21 zeros.
- **BitFaster.Caching.** `ConcurrentLru` acts as a dictionary over steps, async ones included.
  On two threads, it follows a dictionary. It keeps to its capacity, with hits classified.
  Planted: a hit counter that reads and then writes is found to lose a hit. The search paused a
  thread inside BitFaster's own `PaddedLong.cs:35`, which only the plain-code rewrite can do.
- **dotnet-outdated.** A version-locked upgrade keeps the locked parts. An upgraded range is
  satisfied by its new version. Replacing a version in a project file changes only that version.
  Conditions evaluate as written, over `Recursive` expressions. Planted: an unlocked upgrade keeps
  the major version.
- **GameDemo.** The level is won once, when the last coin lands. The game's flow follows its state
  diagram through start, pause, save, win, lose and the main menu, with the repo paused when the
  diagram says. The camera's save data and the collected coins load as saved, through the game's
  own `SerializableTypeResolver`. The camera's follow-lerp never moves away from its target. An
  interpolated, orthonormalized `Transform3D` stays orthonormal. Planted: a coin counts only once
  it lands, which shrinks to one `start()`. In the engine: a `Node3D` keeps the transform it is
  given. Also planted in the engine: a node keeps the name it is given, which shrinks to `"."`.

## What ran, and how long it took

The CLI was the release build of the checkout, run with `nice -n 19 taskset -c 0-3`. Times are
wall-clock, and include the project's own build where there was one to do.

| Project | Command | Exit | Time |
|---|---|---|---|
| Humanizer | `run`, first, before rs #338 | 3 | 3.5s |
| Humanizer | `run`, first, with #338 | 1 | 5.3s |
| Humanizer | `run --only=… --seed=…` | 1 | 2.7s |
| Humanizer | `run --only=RomanReadsBack` | 0 | 2.6s |
| Humanizer | `run --at=PropertyTests.cs:32`, a ForAll line, after dotnet #169 | 1 | 4.1s |
| Humanizer | `run --at=PropertyTests.cs:33`, no ForAll there | 2 | 0.0s |
| Humanizer | `run --replay`, `run --profile=nightly` | 1, 1 | 2.7s, 3.3s |
| Humanizer | `run --statistics --only=…` (no counts shown, rs #341) | 0 | 2.8s |
| Humanizer | the same with rs #345, a `Classified` section | 0 | 7.8s |
| Humanizer | `explain`, `explain RomanIsShort` | 0 | 0.0s |
| Humanizer | `example` (bare), `example <id>` on a one-line chain | 0 | 0.0s, 5.8s |
| Humanizer | `example <id> --propose`, `--accept`, `--remove` on a chain over lines, before #169 | 0, 1, 0 | 0.0s |
| Humanizer | the same after #169: `--propose`, `--accept`, `--remove` | 0, 0, 0 | 0.0s, 6.3s, 0.0s |
| Humanizer | `example <id> --propose` after a pin was taken out (the saved counterexample is gone) | 2 | 0.0s |
| Humanizer | `fuzz --for=20s`, before rs #340 | 3 | 2.4s |
| Humanizer | `fuzz --for=20s`, with #340, before dotnet #173 (no assembly counted) | 3 | 25.8s |
| Humanizer | `fuzz --for=20s`, with both (431 of 9,996 branches in Humanizer) | 3 | 29.3s |
| Humanizer | `corpus`, `corpus --prune`, `corpus --merge=…` | 0 | 0.0s |
| Markdig | `run`, first, 8,007 tests | 1 | 12.0s |
| Markdig | `fuzz --for=20s`, host rounds (VSTest) | 1 | 19.8s |
| Markdig | rerun of what fuzz found, `example <id> --propose`, `example` | 1, 0, 0 | 3.1s, 0.0s, 0.0s |
| NodaTime | `run` at `src/`, the solution | 3 | 5.2s |
| NodaTime | `run` at `src/NodaTime.Test`, 23,628 tests | 1 | 16.9s |
| CommunityToolkit | `run` at the root, the solution | 3 | 1.5s |
| CommunityToolkit | `run` at the HighPerformance tests, 655 tests | 1 | 34.7s |
| CommunityToolkit | `example <id>` of a `[StepBuilder]` failure | 1 | 1.9s |
| BitFaster.Caching | `run`, first, the solution, 1,792 tests | 1 | 76.7s |
| BitFaster.Caching | `example`, `example <id>` of the threaded failure, `explain` | 0, 1, 0 | 0.0s, 2.3s, 0.0s |
| dotnet-outdated | `run`, first, 633 tests | 1 | 187.1s |
| GameDemo | `run` in the test project | 1 | 3.0s |
| GameDemo | `fuzz --for=20s`, host rounds (VSTest) | 3 | 19.8s |
| GameDemo | `run` at the game's root, before the test project was in the solution | 2 | 0.9s |
| GameDemo | `run` at the game's root, with it | 1 | 4.4s |

What each exit meant:

- Every exit 1 above is a planted failure, or a failure fuzz found. Each printed the shrunk
  counterexample, a pin line and a rerun line that reproduced it.
- Humanizer's first `run` exited 3 because xUnit v3 3.1 refuses the testing platform's
  `--filter`, which the CLI used for a class (rs #337). With #338, every selection on xUnit v3 is
  by `--filter-method`, which every 3.x and 4.x version takes.
- NodaTime's solution-level `run` exited 3, with the CLI's "the build failed before any property
  ran". NodaTime's own `NodaTime.TzValidate.NodaDump` treats NU1902, a SharpCompress advisory, as
  an error at restore. That is the project's build, not the CLI. Run in the test project, it
  passes.
- CommunityToolkit's root `run` exited 3 the same way. The solution has `net8.0-windows`
  projects, which need `EnableWindowsTargeting` on Linux.
- The `--at` refusal (2) and the `--propose` refusal after a pin (2) were each a mistake in the
  command, with the line to run instead. A pin consumes the saved counterexample, so proposing it
  again needs a rerun first.
- `fuzz` exits 3 when it found nothing new but a property already fails. Every project here had a
  planted failure. On VSTest, fuzz says it runs host rounds rather than coverage-guided, and why.
- GameDemo's root `run` exited 2 because the test project wasn't in `GameDemo.sln`, so none of
  the registered properties ran. The message says so and names them.
- BitFaster's 13 failures were its planted race and 12 of its own soak tests, "Exceeded 64
  attempts to create a lifetime". Those 12 fail on four pinned cores with the rewrite off too:
  9 or 10 of 126 with it off, and 11 or 12 with it on.

There is no mutastic for .NET, so CV1 has no mutation runs.

## Godot: engine support

GameDemo is a Godot 4 game built with `Godot.NET.Sdk` 4.7.1. It ran under Godot v4.8 stable
(mono), headless.

- **Retargeting to `net10.0` works.** The game targets `net8.0`, and this machine has only the
  .NET 10 runtime. Changing `TargetFramework` to `net10.0` built with the SDK as it is, and Godot
  4.8 loaded and ran it. `godot --headless --import` and `--run-tests` both work, as long as
  `dotnet` is on the `PATH`. Without it, Godot fails to find `hostfxr` and says so.
- **Plain `dotnet test` on engine-free logic works.** A test project references the game's csproj.
  The game's csproj needs `<Compile Remove="proptests/**" />`, as it globs every `.cs` file. The
  game's logic, its repos, its LogicBlocks state machines and its serializer all run without the
  engine, and so do Godot's maths types (`Vector3`, `Basis`, `Transform3D`). Anything that calls
  into the engine (`Node`, `Input`) can't.
- **Properties inside the engine work.** Proptastic was added to the game's test dependencies.
  Properties were written as GoDotTest tests and run with `godot --headless --run-tests
  --quit-on-finish`. They drew, shrank (a node's name to `"."`) and saved the counterexample, and
  the next run replayed it first. They used real `Node3D`s under the test scene.
- **What doesn't work in the engine.**
  - There's no rerun line, as the host is unknown, but the seed is printed.
  - Files went to `.godot/mono/temp/bin/proptastic`, a cache the editor clears, where the CLI
    doesn't look (dotnet #187). With dotnet #188 they go to the game's own `bin/proptastic`, with
    a `.gdignore`. `proptastic explain` and `example` at the game's root then show the in-engine
    properties, and `example <id>` pins one. The CLI still can't run a property in the engine,
    as it has no Godot host. `example` says the property wrote no event when it checks the pin,
    and `run` at the game's root runs the plain test project.
  - Godot prints its own errors, with a C# backtrace, for every try that calls the engine wrongly.
    Here that was an empty node name, nine times while shrinking.
  - The game's own `GameTest::CapturesMouse` fails headless, because the mouse can't be captured.
- **The game's own tests.** The GoDotTest suite ran 278 passed and 1 failed, the headless mouse
  test above, under `net10.0`.

## The surprises

| # | Surprise | Where | Issue | Fix |
|---|---|---|---|---|
| 1 | NUnit 5 hands back a copy of its assertion results, so the assertions shrinking caught were never forgotten, and a failure's card listed every shrink step's failure | Markdig | dotnet #170 | dotnet #171, 7929cbc |
| 2 | Installed by project reference, as the README says until the first release, the library brings neither the `[StepBuilder]` generator (an interface marked with it silently generates nothing) nor the plain-code rewrite for threads | CommunityToolkit, BitFaster | dotnet #174 | dotnet #175, e4afc5f (README) |
| 3 | A chain over several lines was registered at its `Check` line, so `example <id>`, `--accept` and `--at` found no `ForAll` there and refused | Humanizer | dotnet #168 | dotnet #169, fc8fce3 |
| 4 | xUnit v3 before 4.0 refuses the testing platform's `--filter`, which the CLI used for a class, so a run with a changed class exited 3 | Humanizer | rs #337 | rs #338, 6c88cda |
| 5 | `fuzz` gave an xUnit v3 app whose runner is the testing platform (`UseMicrosoftTestingPlatformRunner`) xUnit's `-method`, which it refuses, and said the test binary failed; and `--cover` never reached `proptastic-cover` on C# | Humanizer | rs #339 | rs #340, 3fd1cfd |
| 6 | `proptastic-cover` chose the code under test by a PDB beside it, so a project built with `DebugType` `embedded` was never rewritten, and fuzz searched blind while saying it was coverage-guided | Humanizer | dotnet #172 | dotnet #173, 1ca496c |
| 7 | `Any<T>()` drew a record with `required` properties and no positional constructor as `new T()` every try, so a property over it passed without testing anything; `With` said the record didn't hold the property | GameDemo | dotnet #176 | dotnet #178, 8ef2608 (refused) |
| 8 | An xUnit v3 test under VSTest printed a rerun line with `--filter-method`, which VSTest refuses as an unknown switch | GameDemo | dotnet #180 | dotnet #181, 4bcbd45 |
| 9 | `--at`'s refusal says `forAll`, Java's word, on a C# file | Humanizer | rs #342 | rs #343, 6b929b1 |
| 10 | `run --statistics` shows no counts: `dotnet test` hides a passing test's output, though each event holds them | Humanizer | rs #341 | rs #345, 85ac57e, printed from events (agreed with the coordinator) |
| 11 | `example <id>` on a stateful or threaded property pins `.Example(…).Via(…)`, but C#'s `StatefulProperty` and `ThreadedProperty` have no `Via`, so the pin doesn't compile and is backed out; a typed step's pin also needs a `using static` that `example` doesn't add | CommunityToolkit, BitFaster | dotnet #182 | contract |
| 12 | Decision 192's elision is wrong through a `Map` or a `Domain(…, make)`: a part's redraw is credited to the printed item, so `values = [_]` is printed where `[0.0]` passes | dotnet-outdated, a fixture | — | contract |
| 13 | A run inside Godot keeps its files under `.godot/mono/temp/bin`, a cache the CLI doesn't read, so in-engine counterexamples are lost to the person | GameDemo | dotnet #187 | dotnet #188, 6cab469 |

MSTest prints the rerun line with ` ---> ` and the inner exception glued to its end.
`scripts/frameworks.sh` already cuts it from the samples' output. It's MSTest's own formatting,
so it was noted and not filed.

Real findings in the projects, not filed upstream:

- **Humanizer.** `1001.ToMetric().FromMetric()` is `1000.9999999999999`: a metric string doesn't
  read back exactly.
- **dotnet-outdated.** With `--version-lock Major`, when the referenced version isn't on the feed,
  it upgrades across a major version.
- **Markdig.** `fuzz` found that `">#\n>"` doesn't render back to itself when parsed with
  `TrackTrivia`, after 100,173 tries.
- **NodaTime.** The solution doesn't restore on Linux with the current advisory database, from
  NU1902 treated as an error in a tool project.

### For the coordinator: what's the contract's

- **Decision 192 through a mapped value (#12).** The fixture went to the coordinator by message.
  Its smallest form is `ForAll(Lists(Any<Parts>().With(…).Map(parts => new Version(…))))`
  failing on `Major == 0`, which prints `values = [_]` where `[1.0]` is the honest answer. Rust
  prints `[_]` for the same property over `domain_of(…)` too. The coordinator has taken the rule
  wording, the contract case, and the Java, Rust and Swift fixes. C#'s elision is unchanged until
  then, and the fixture is kept.
- **`run --statistics` (rs #341).** Agreed as "run prints the counts from events", and done in
  rs #345, on every host.
- **`Via` on stateful and threaded chains (dotnet #182).** `via` is a chain word in the contract,
  and Java's `StatefulProperty` and `ThreadedProperty` have it. C#'s don't, so `example` can't pin
  a stateful or threaded counterexample. Adding it is a new public member.
- **Records with `required` members (dotnet #176).** Decision 84 draws positional records. C#'s
  other common record shape, `required` init properties, as save data and DTOs are written, is
  refused now rather than drawn empty. Whether `Any<T>()` should draw those members is a design
  call.
- **A Godot host.** Properties run inside the engine, and with dotnet #188 the CLI reads what
  they keep, but it can't start or select them there.
- **One target framework.** The library is `net10.0` only, so every test project here had to be
  retargeted to it, dropping its `net8.0` or `net48` targets, and the Godot game with it. A second
  target is a design call.

## What passed cleanly

- Every library feature tried did what its docs say:
  - `Any<T>().With(…)` on positional records, `Domain(…)`, `Map`, `FlatMap` (nested too),
    `Edges`, `WrittenAs`, `Matching`, `Bytes`, `Recursive`, `OneOf`, `Elements`;
  - `Classify`, `Assume`, `Example`, `CheckAsync`;
  - `Steps` with `Step`, `StepAsync` and `Invariant`, `[StepBuilder]`'s typed steps;
  - `Threads(2)` and `Follows(…)` with the plain-code rewrite;
  - `Follows(Command(…))` against a Python model.
- Shrinking: every counterexample came back small: 18, `"#"`, 30 January 2001, one `Write` of 21
  zeros, two one-step threads, one `start()`, `">#\n>"`.
- The race was found paused inside the library under test, at `PaddedLong.cs:35`. That is the
  plain-code rewrite at work in a real concurrent cache.
- `run` under xUnit v2, xUnit v3 on MTP and on VSTest, NUnit 4 and 5, and MSTest 4, in test
  projects and solutions: `--only`, `--at`, `--seed`, `--replay` and `--profile`, and the
  registered-but-not-run warning.
- The rerun lines, the `Next:` lines, and saved counterexamples replayed first. `explain`'s card,
  `example`'s pin, `--propose`, `--accept` and `--remove` on chains on one line and over several
  (after #169), and its refusals, each with the line to paste.
- `fuzz` with coverage (after #340 and #173) and in host rounds, finding a real Markdig bug.
  `corpus`, `corpus --prune` and `corpus --merge`.
- Running properties inside Godot, headless.

## Windows and macOS

These weren't run here. Like RV1's, the corpus isn't in CI: it builds seven projects from the
network, and its value is in what it found once. What needs a Windows or a Mac:

- The plain-code rewrite's `dotnet exec` from MSBuild, and `proptastic-cover`'s copy under `bin`,
  on NTFS paths.
- `example` on files with CRLF endings: the pins here were all made on LF.
- The `@@` response-file argument that #181 reads, as xUnit's adapter writes it on Windows.
- Godot's headless runs, which on Windows load .NET from another place.
- CommunityToolkit's Windows-only projects, which build only there.

## Is the gate met?

Nearly. The edition runs seven real projects end to end, under every common test framework and
runner, and in a game engine. Its failures read well, and its fixes are merged: here
#169, #171, #173, #175, #178, #181 and #188, and in proptastic-rs #338, #340, #343 and #345. What a
user meets on day one that's still open:

- `example` can't pin a stateful or threaded counterexample (dotnet #182).
- Records with `required` members are refused rather than drawn (dotnet #176).
- The decision 192 elision through a `Map`, which the coordinator is taking.

All three are the contract's to decide. With them decided, and a NuGet package, so that the
generator and the rewrite come with the reference (S2), the gate is a rerun of this corpus away.

## Rerun against packages

CV1's last condition was a package that brings the generator and the rewrite with the reference
(S2). On 25 December 2026 `dotnet pack` was run on proptastic-dotnet `main`, and the corpus was
run again against the packages, from a local folder feed, by `PackageReference` alone: no project
reference, no analyzer item, no imported targets. Each project was cloned again at the same tag,
and the properties were written again as above. The packages were published nowhere. The CLI was
proptastic-rs `main` at 52c44d6, then, for the pins, the pin fix's branch (rs #346) at de176c7 with the
packages packed from `main` at 7984d94, after dotnet #203 gave the stateful and threaded chains
`Via`.

### The packages

`dotnet pack Proptastic.slnx` makes four, each with a symbols package beside it:

| Package | What it holds | Depends on |
|---|---|---|
| Proptastic | `lib/net10.0` and `lib/netstandard2.1`; the step builder, `analyzers/dotnet/cs/Proptastic.Generators.dll`; the build step, `buildTransitive/net10.0/Proptastic.targets` and `buildTransitive/netstandard2.1/Proptastic.targets`; `tools/cover`, `proptastic-cover` with Mono.Cecil | Proptastic.Sync |
| Proptastic.Sync | `lib/net10.0`, `lib/netstandard2.1` | nothing |
| Proptastic.Zones | `lib/net10.0` | Proptastic, NodaTime exactly 3.3.7 |
| Proptastic.FSharp | `lib/net10.0`, `lib/netstandard2.1` | Proptastic, FSharp.Core 6.0.0 or later |

A project that references only Proptastic.Zones or Proptastic.FSharp still gets the step builder
and both build targets through Proptastic. `just package` now checks each of those paths
(dotnet #205).

### What ran

The same commands as CV1's, against the packages. Every exit was the one CV1 had, or better.

| Project | Frameworks tested | Command | Exit | Time |
|---|---|---|---|---|
| Humanizer | net10.0, net8.0 | `run`, 30,796 tests | 1 | 7.1s |
| Humanizer | | `run --only=… --seed=…`, `--only=RomanReadsBack`, `--at=…:70`, `--at=…:71` | 1, 0, 1, 2 | 2.7s each, 0.0s |
| Humanizer | | `run --replay`, `--profile=nightly`, `--statistics --only=TruncationFits` | 1, 1, 0 | 2.8s, 2.9s, 2.7s |
| Humanizer | | `explain`, `explain RomanIsShort`, `example` | 0 | 0.0s |
| Humanizer | | `example <id>`, `--remove`, `--propose`, `--accept`, `--remove` | 0 each | 5.8s, 0.0s, 0.0s, 6.1s, 0.0s |
| Humanizer | | `fuzz --for=20s`, coverage-guided (431 of 9,996 branches) | 3 | 27.2s |
| Humanizer | | `corpus`, `corpus --prune` | 0 | 0.0s |
| Markdig | net8.0, net10.0 | `run`, 8,007 tests | 1 | 6.2s |
| Markdig | | `fuzz --for=20s`, host rounds | 1 | 22.7s |
| Markdig | | rerun of what fuzz found, `example <id> --propose`, `example`, `--remove` | 1, 0, 0, 0 | 2.7s, 0.0s |
| NodaTime | net10.0 | `run` at `src/NodaTime.Test`, 23,628 tests | 1 | 17.0s |
| NodaTime | | `run` at `src/`, the solution (NU1902, as before) | 3 | 10.2s |
| CommunityToolkit | net8.0, net10.0 | `run` at the HighPerformance tests, 655 tests | 1 | 40.8s |
| CommunityToolkit | | `example <id>` of the `[StepBuilder]` failure, with dotnet #203 and rs #346 | 0 | 5.4s |
| CommunityToolkit | | `example <id> --remove` | 0 | 0.0s |
| BitFaster.Caching | net6.0, net10.0 | `run`, the solution, 1,788 and 1,554 tests | 1 | 83.9s |
| BitFaster.Caching | | `example`, `explain` | 0, 0 | 0.0s |
| BitFaster.Caching | | `example <id>` of the threaded failure, with rs #346 | 0 | 11.1s |
| dotnet-outdated | net8.0, net10.0 | `run`, 633 tests | 1 | 374.6s |
| GameDemo | net8.0 | `run` in the test project | 1 | 2.0s |
| GameDemo | | `fuzz --for=20s`, host rounds | 3 | 22.0s |
| GameDemo | | `godot --headless --run-tests`, in the engine | 1 | — |
| GameDemo | | `explain`, `example` at the game's root | 0, 0 | 0.0s |

What it showed:

- **The package brings everything with the reference.** `[StepBuilder]` interfaces generated their
  steps in CommunityToolkit with no analyzer item, and the typed pin said `// using static
  …WrittenStep;`. BitFaster's planted race was found paused inside BitFaster's own code,
  `paused before it reads at PaddedLong.cs:24`, with no imported targets. In a scratch consumer,
  a plain `lock` was paused mid-step (`paused before it takes monitor of Racy.guard`), and an F#
  project through Proptastic.FSharp ran both build targets.
- **Most of the retargeting is gone.** CV1 moved every test project to `net10.0` alone. With the
  `netstandard2.1` build in the package, test projects on net8.0 (Humanizer, Markdig,
  CommunityToolkit, dotnet-outdated, the Godot game) and net6.0 (BitFaster) run as they are, and
  steps on threads with the rewrite work on that build too. The same seed drew the same inputs on
  both builds: Markdig's planted failure shrank to `"#"` on net8.0 and net10.0 alike. Only the
  .NET Framework targets, net48 and net472, still had to go (dotnet #209).
- **The Godot game keeps its own framework.** It stayed on net8.0 with Godot.NET.Sdk 4.7.1, and
  Godot 4.8 ran properties inside the engine from the package: one passed over 50 real `Node3D`s,
  one planted failure shrank and was saved to the game's `bin/proptastic`, and `explain` and
  `example` at the game's root listed both the engine's properties and the test project's.
- **The pins.** CommunityToolkit's `[StepBuilder]` counterexample now pins: `example` added
  `.Example(Write([0, …])).Via("proptastic: c79a2c939")` and `using static
  CommunityToolkit.HighPerformance.UnitTests.Proptastic.WrittenStep; // proptastic: c79a2c939`
  after the file's usings; the replay compiled and still failed, as saved, and `--remove` took
  out both lines. BitFaster's threaded counterexample pins too: on a chain whose `.Threads(2)` shares
  its line with `.Tries(50).Check();`, `example` broke the line after `.Threads(2)` and put
  `.Example(Thread(Step("hit")), Thread(Step("hit"))).Via("proptastic: c5664d6d3")` between; the
  replay still failed, as saved, and `--remove` took the pin out, leaving the chain broken over
  two lines, which compiles as before. Both closed dotnet #182.
- **Shrinking and findings were as before.** 18, `"#"`, 1 February 0001 for a month that's 28
  days (the domain differs from CV1's), one `Write` of 21 zeros, two one-step threads, one
  `start()`. Fuzz found another Markdig bug: `Normalize` isn't idempotent on `"a #\n-"`, after
  283,151 tries.
- BitFaster's own soak tests failed as in CV1, 14 of them on net10.0 and none on net6.0, with the
  rewrite on.

### The surprises

| # | Surprise | Where | Issue | Fix |
|---|---|---|---|---|
| 14 | A .NET Framework target restored the package without a word, then failed on every name with CS0246: the build step at `buildTransitive`'s root made NuGet count the package as fitting any framework | NodaTime (net48) | — | dotnet #205, c0b7fba: the build step goes under each framework, and restore says NU1202 |
| 15 | F#'s PT0013 never fired for the F# package's own words: the scan knew `Proptastic.Property` and not `Proptastic.FSharp.Property`, which `forAll` returns | a scratch F# consumer | — | dotnet #207, 7984d94 |
| 16 | A test project on two frameworks runs each property twice into one `bin/proptastic`: the second framework replays what the first saved, and the summary shows whichever wrote last | Humanizer, Markdig, CommunityToolkit | dotnet #209 | — |
| 17 | A property that failed its filter health check is summed up as "didn't run", with advice to delete the manifest: the library writes no event for it, and the contract has none | dotnet-outdated | rs #348 | — |
| 18 | On a threaded chain with `.Threads(…)` on the line after `ForAll(…)`, the pin went in before `.Threads(…)`, where it binds to the stateful `Example` | BitFaster | — | rs #346 |
| 19 | A pin that didn't compile showed the build's last lines, which in a project with many analyzer warnings hid the error | CommunityToolkit | — | rs #346: it shows the errors |

Proptastic.Zones pins NodaTime at exactly 3.3.7, on purpose, as its tz database is what a failure
names. A project on another NodaTime version gets NU1605 or NU1608 from restore. It's noted, not
filed: it's the design.

### Is the gate met now?

Yes, from the corpus's side. Every project ran end to end by `PackageReference` alone, with the
generator and the rewrite coming with it, on the frameworks the projects test on but .NET
Framework, and in the Godot engine. Of what CV1 left open: `example` pins stateful and threaded
counterexamples (dotnet #203, rs #346), and the package exists and holds what a project reference
lacked (S2). Records with `required` members (dotnet #176) stay refused, which is safe: a property
over one says so rather than passing empty. The decision 192 elision through a `Map` was fixed in
dotnet #189. What's filed for after 1.4.0: .NET Framework and test projects on several
frameworks (dotnet #209), a failed health check said not to run (rs #348), and a Godot host
(rs #347). rs #346 has to be in the CLI that ships beside 1.4.0, or `example` on a typed step
or a threaded chain is still backed out.
