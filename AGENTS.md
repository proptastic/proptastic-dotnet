# Working on proptastic-dotnet

proptastic-dotnet is property-based testing for C#, one edition of a library with one vocabulary
across Java, Rust, Swift and .NET: `ForAll(Lists(Integers())).Example([0, 0]).Check(xs => …)`,
inside a plain test method. proptastic/proptastic's VOCABULARY.md is the vocabulary and the rules
for what a failure prints; its `contract/v1.json`, pinned here in `contract/`, holds the same
words, decisions and recorded cases in a form a test can check. This file is the conventions the
code is held to, and why. They're proptastic's and mutastic's, so a habit learned in one
repository holds in the others.

Use `just <verb>`: `just --list` shows them. Run `just check` before a pull request; `just ci` is
what CI runs. Call `dotnet` directly only when no recipe exists.

## Build

```sh
just setup         # once per clone: the commit message hook
just start-here    # what the repository is, how to try it and where things are
just check         # format, analyzers, the hooks' cases and the tests
just fmt           # format the code
just lint          # the format and analyzers, without the tests
just test --filter-class '*ChoicesTests'  # one class's tests
just test-library   # the library's tests alone; just test-docs, the docs'
just test-portable # the tests against the .NET Standard 2.1 build, Unity's
just challenge     # the shrinking challenge from 1,000 seeds, in C# and F#
just evaluating    # the evaluating shrinking benchmark from 20 seeds, in C# and F#
just package       # pack each package and check what NuGet shows of it
just audit         # every package with a known vulnerability, the samples' too: none, or it fails
just mutate        # Stryker.NET on Proptastic.Zones into artifacts/mutation; nightly, no floor yet
just coverage      # what the tests cover of src, into artifacts/coverage: the floors are line
                   # 87% (target 90%) and branch 81% (target 85%)
just docs          # the API reference, built with docfx into artifacts/reference
```

What every package says on NuGet is `src/Directory.Build.props`'s: the project, never a person, as
its author, the licence, the docs and repository URLs, the README, tags, SourceLink and a symbols
package. A link in README.md is absolute, as NuGet shows it apart from the repository. `just
package` packs into a scratch folder and checks each nuspec; CI runs it. Pushing a package is a
release's.

Every package comes from nuget.org: `nuget.config` clears every other source and maps each
package, `*`, to it, so a source a machine adds of its own can't supply one in its place, and
each restore is locked to `packages.lock.json`.

`just coverage` measures what the library's tests cover of `src`, C# and F#, line and branch, with
Microsoft Testing Platform's coverage extension, into `artifacts/coverage`. CI runs `just coverage
check` on Linux, which fails below the floors `scripts/coverage.sh` sets: line 87%, target 90%,
and branch 81%, target 85%. A floor is where the code was, rounded down to a whole percent: it's
raised as the code gets there, never lowered to pass (rules 4 and 5).

The library targets `net10.0`, the oldest .NET still supported (8 and 9 ended on 10 November
2026), and builds with the .NET 10 SDK `global.json` names. Tests run on xUnit v3 under the
Microsoft Testing Platform. A failure must print the same on Linux, Windows and macOS. Pull
requests, the merge queue and pushes to main run Linux and Windows; the full run, every system,
runs each night and by hand, `gh workflow run ci.yml --ref <branch>`. A change to code only macOS
runs is run there by hand before it merges, and a release's commit must have passed a full run
before its tag (`scripts/full-run.sh`, RELEASING.md).

The library and Proptastic.Sync also build for `netstandard2.1`, the profile Unity compiles
against, from the same files and with the same words. What .NET Standard 2.1 lacks is in each
project's `Portable/` folder, compiled for it alone: .NET's members as C# 14 extension members, and
its types (`Int128`, `Rune`, the immutable collections, `[GeneratedRegex]`, made by
`src/Proptastic.Portable.Generators`) as the library's own, which `Portable/Usings.cs` names as
.NET 10's are named. A file named `*.Net.cs` is compiled for .NET 10 alone, where .NET 10 has what
the other can't: generic math, `DateOnly` and `TimeOnly`, `System.Threading.Lock`. JSON is the
library's own, `src/Proptastic/Json`, on both, as Unity has no System.Text.Json. `just
test-portable` runs the tests against that build, on .NET 10: every test but those with a
`Needs` trait (`tests/Proptastic.Tests/Isolation/Needs.cs`), and `Builds/transcript.txt` holds
both builds to the same draws, shrinks, failures and files. A difference between the builds is a
registered difference in the contract.

The API reference is DocFX's, built from the `///` doc comments every public declaration must
have (`GenerateDocumentationFile` with warnings as errors), by `docs/reference/docfx.json`. DocFX
is pinned as a local tool in `dotnet-tools.json`; `just docs` builds the reference, failing on a
warning, and CI runs it on every pull request. A public declaration only proptastic's own code
calls is marked `[EditorBrowsable(EditorBrowsableState.Never)]`, as Java's is `@Internal`, and
the reference leaves it out (`docs/reference/filter.yml`). Publishing the reference is a
release's, not CI's: a release's tag runs `.github/workflows/reference.yml`, which adds it to the
`gh-pages` branch GitHub Pages serves, at https://proptastic.github.io/proptastic-dotnet/X.Y.Z/,
and fails until that serves (RELEASING.md).

Each test gets folders of its own for what proptastic saves and reads back, as a settings scope
over the environment's: `tests/Proptastic.Tests/Isolation/OwnFolders.cs`, on every test of the
assembly. A test never reads what another, or an earlier run, left. A test that checks more than
one property under one name gives each its own with `OwnFoldersAttribute.Fresh()`, or the second
would replay what the first saved.

The contract's models are a program, `serve`, that a release of proptastic/proptastic-contract
carries for Linux and Apple silicon. `contract/serve/SHA256SUMS` is the release followed; to
follow a newer one, replace it with that release's, in a pull request of its own. The tests that
ask it (`BoundNamesTests`) run where `PROPTASTIC_TEST_SERVE` names it, and always in CI on Linux,
which fails them without one; elsewhere they're reported skipped:

```sh
export PROPTASTIC_TEST_SERVE="$(sh scripts/fetch-serve.sh contract/serve/SHA256SUMS)"
```

The C# the docs show is in `docs/`, a test project and the libraries it tests, `just test` runs
with the rest. A page or the README shows a region of its code, `// snippet: name` to
`// end snippet`, and a failure only as `dotnet test` printed it: each property that fails on
purpose is marked `[FailsOnPurpose]`, skipped in a plain run, and its page's test runs it alone,
in a `dotnet test` of its own, and holds what it printed to `docs/output/<page>/<name>.txt`.
`docs/csharp.json` is every snippet and capture, which proptastic's site pins at a commit. Each
C# block of the README follows a marker, `<!-- snippet: a b -->` or `<!-- capture: … -->`, and
`ReadmeTests` holds it to what it names. A change to what a failure prints fails those tests
until `just docs-output` writes them again: read the diff. A snippet may hold another, a part a
page shows alone. A capture marked `Coloured` is taken again as a terminal 80 columns wide shows
it, into `<name>.ansi`, its escapes kept, which the export has under `coloured`.
`docs/output/fixed/` is no test's: it's the fixed bill proptastic.io ends on, as `just
capture-fixed` runs it, C#'s through the proptastic command; run it after a change to the bill.

Each word of the vocabulary has an example in the doc comment of a declaration that spells it, an
`<example><code>` after its summary (the contract's D9). The build writes each as a test of
`Proptastic.Docs`: `Proptastic.Docs.Examples` reads the documentation files the compiler writes for
`Proptastic` and `Proptastic.Zones` and makes a test class per type, its statements a test's body
with `Properties`', `Internet`'s and `Regions`' words and xUnit's assertions in scope, and a record
or class it declares at its left edge a type of the class. So an example that stops compiling fails
the build, and one that stops passing fails `just test`. `ExampleWordsTests` fails on a word with
none: each word of the contract's but those a C# difference registers as pending or absent, and
those too once a public declaration spells one. Write `<` and `&` in an example as `&lt;` and
`&amp;`, as XML has them. A block that isn't to run, output or a sketch, is
`<code language="text">`.

## Code conventions

Formatting is `dotnet format`'s, configured in `.editorconfig`, with the SDK `global.json` pins:
that is the spec, not taste. The F#, every `.fs` in `src`, `tests`, `docs` and `samples`, is
Fantomas's, pinned in `dotnet-tools.json`, as `dotnet format` doesn't read F#.

1. Every warning fails the build (`TreatWarningsAsErrors`, the `latest-recommended` analyzers and
   the code style enforced in the build). A warning nobody acts on hides the next one.
2. One formatter, pinned with the SDK. Layout is not a conversation.
3. A snippet must stand alone. Code is read without its usings or its file: in a review, a chat,
   an article. Prefer the form that survives being torn out.
4. Limits are set where the code already is, then held. A limit above the code is one you have
   already failed.
5. When something exceeds a limit, split it and name the pieces. Don't raise the bar, and never
   lower a floor (coverage, mutation score) to make a build pass: fix what moved it.
6. A check earns its place by finding something worth fixing.
7. When you reject a rule, write the reason beside the rule. A `#pragma warning disable` or
   `[SuppressMessage]` carries a comment above it saying why the rule is wrong there. So does a
   null-forgiving `!`, where a pattern, a guard or `[NotNullWhen]` can't prove null never reaches
   it: the reason goes at the end of its line, or on the line above it or its statement. In `src`,
   the repository's own analyzers, `src/Proptastic.Shape`, fail the build on a `!` (PTR001) or a
   pragma (PTR002) with none.
8. Name and structure carefully; let the formatter handle whitespace.
9. Boundaries are asserted in tests, not described in comments.
10. A test that skips when its inputs are missing has checked nothing. Let the everyday task
    skip, saying so; make CI run one that fails.
11. A line should read as a sentence. Name locals for what they hold, in words: no single
    letters but a loop index. A lambda's parameters are words too, and in a check they're what
    the failure prints (`xs = [0, 0]`), so name them as the reader should see them. Use `var`
    when the right-hand side names the type.
12. Name what you'd otherwise repeat or imply. A LINQ chain of three or more steps inside a bigger
    method becomes a private method named for what it returns.
13. Say what the collection is. `Contains` followed by `Add` means a `HashSet`.
14. Name every regex group, including the ones nothing reads back. Never read a group by number.
15. One concern per type.
16. Methods fit a screen: 25 lines, a cyclomatic complexity of 10 (CA1502, set in
    `CodeMetricsConfig.txt`), and 4 parameters. Past 4 parameters is a type waiting to be named.
    The one exception is the fluent vocabulary's typed arities (`ForAll` and every `Property`:
    one parameter per draw, each of its own type, which `params` would lose). The lines and the
    parameters are held in `src`, the tests and the docs by an analyzer of the repository's own,
    `src/Proptastic.Shape` (PTS001 and PTS002), which counts as Java's Checkstyle does, but for a
    test's strings, counted as one line; `.editorconfig` sets the limits, and the exceptions
    beside them. The F# everywhere is held to the same by FSharpLint, pinned in
    `dotnet-tools.json` and set in `fsharplint.json` (`scripts/fsharplint.sh`), which counts a
    body's lines of code, not its blank lines and comments. A body that was over a limit when
    it came says so where it is, `recorded, to split`. It holds an F# file to 500 lines
    (`maxLinesInFile`), as Swift's are. A table of data is held to 25 lines too, with no
    exception of its own: split it by kind where that reads better, and where it doesn't,
    suppress that one in place with its reason. Past the typed arities, F# exempts from the 4
    parameters only what its compiler requires: an SRTP type witness and `and!`'s
    `MergeSources5` and `MergeSources6`. FSharpLint exempts nothing by name, so each is
    suppressed in place, its reason pointing to this rule.
17. Null is a compile error (`<Nullable>enable</Nullable>`, warnings as errors). Say `?` where a
    null is meant.
18. Commits follow Conventional Commits and 42/72: `type(scope): subject` in at most 42
    characters, imperative and lower case; a blank line; then a body wrapped at 72 that says why.
    The diff already says what. The types are `feat`, `fix`, `docs`, `test`, `refactor`, `perf`,
    `build`, `ci`, `chore` and `revert`. `.githooks/commit-msg` checks each message (`just setup`
    turns it on), and CI checks every new commit. A pull request's title becomes its squash
    merge's subject with " (#N)" added, so it keeps to 42 too. Brian merges, with
    `.githooks/merge-pr <number> [body-file]`, never `gh pr merge` by hand.

## proptastic's own rules

- **Clean-room.** No other property-testing library's code is read, copied or run to write
  proptastic: not FsCheck, CsCheck, Hedgehog or any other. Words and ideas come from
  VOCABULARY.md and its design notes, and from proptastic's own editions, which are ours.
- **One vocabulary.** A public name is the same word in every edition, cased as C# cases it,
  `ForAll`, `AtLeast`. A name that differs is a registered difference in the contract, with the
  reason.
- **The failure message is a contract.** mutastic parses it: the counterexample on the line two
  spaces in, the stacked form, the `0x` seed. The contract's recorded cases hold it byte for byte.
- **A seed draws the same inputs.** The random stream is keyed on the test method's name, never
  its class, so mutastic's renamed copies of a test draw what the original drew.
- **The same choices draw the same values, and shrink the same way, in every edition.** The
  contract's `shrinks.traces` hold the shrinker to every other edition's, candidate for candidate.
- **Escape what can't be seen.** Values and pin lines escape control, format and bidi
  characters, so a drawn string can't hide or reorder what a person or an agent reads.
- **Brian's alone:** the API's names, making a release, tags, NuGet publishing, rulesets and
  required checks, and secrets.
