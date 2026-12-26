# proptastic for C#

*Say what must hold for every input, and proptastic finds the input where it doesn't.*

[![CI](https://github.com/proptastic/proptastic-dotnet/actions/workflows/ci.yml/badge.svg)](https://github.com/proptastic/proptastic-dotnet/actions/workflows/ci.yml)
[![Docs](https://img.shields.io/badge/docs-docs.proptastic.io-blue)](https://docs.proptastic.io/)
[![Licence](https://img.shields.io/badge/licence-Apache%202.0-blue)](https://github.com/proptastic/proptastic-dotnet/blob/main/LICENSE)

An example-based test checks the inputs you thought of, and the bug is often in one you didn't.
A property says what must hold for every input, and proptastic draws input after input, shrinks a
failure to the smallest input that still fails, prints the line that pins it as an example, and
gives you the seed that replays it.

This is the C# edition of proptastic, one library with one vocabulary across Java, Rust, Swift and
now .NET, built to the one contract every edition keeps. Its first release is 1.4.0, numbered as
the train whose features it ships, for C# and F#, on .NET 10 and in Unity.
The [docs](https://docs.proptastic.io/) are the place to start, for every edition.

## A property in C#

<!-- snippet: quickstart-test quickstart-property -->
```csharp
using Xunit;
using static Proptastic.Properties;
using static Sorting.Sorter;

namespace Sorting.Tests;

public class SortTests
{
    [Fact]
    public void SortsThreeNumbers() => Assert.Equal([1, 2, 3], Sort([3, 1, 2]));

    [Fact]
    public void SortKeepsSize()
    {
        var ints = Lists(Integers());
        ForAll(ints).Check(xs => Assert.Equal(xs.Count, Sort(xs).Count));
    }
}
```

`dotnet test` fails it, with the list made as small as it goes and the line that pins it:

<!-- capture: docs/output/quickstart/first.txt -->
```text
failed Sorting.Tests.SortTests.SortKeepsSize
  Xunit.MicrosoftTestingPlatform.XunitException: Proptastic.PropertyFailedException : ↳ Assert.Equal(xs.Count, Sort(xs).Count)   SortTests.cs:24

  SortKeepsSize failed after 2 tries (seed 0x5eed)
    shrunk counterexample: xs = [0, 0]
                   pin it: .Example([0, 0])
                    rerun: PROPTASTIC_SEED=0x5eed dotnet test --filter-method 'Sorting.Tests.SortTests.SortKeepsSize'
  ---- Assert.Equal() Failure: Values differ
  Expected: 2
  Actual:   1
```

A check that awaits is awaited in turn:

<!-- snippet: readme-async -->
```csharp
[Fact]
public async Task SavedOrdersLoad()
{
    await ForAll(Lists(Integers()))
        .CheckAsync(async xs => Assert.Equal(xs, await store.RoundTrip(xs)));
}
```

A failure is a `PropertyFailedException`, so it fails the test under any test framework: its
message is the shrunk counterexample and the line that pins it, and its inner exception is what the
check threw.

## Install

Nothing is on NuGet yet. Until the first release, reference the library from a clone:

```sh
git clone https://github.com/proptastic/proptastic-dotnet.git
dotnet add <your test project> reference proptastic-dotnet/src/Proptastic/Proptastic.csproj
```

A project reference brings the library alone, not the two things the package adds to a build:
`[StepBuilder]`'s generator, without which an interface marked with it generates nothing and its
steps don't compile, and the build step that rewrites plain code so steps on threads switch inside
it, without which they switch only at `Proptastic.Sync`'s locks and atomics, and say so. To have
both, build the clone once, `dotnet build proptastic-dotnet/Proptastic.slnx`, and add to the test
project, the paths from it to the clone:

```xml
<ItemGroup>
  <ProjectReference Include="proptastic-dotnet/src/Proptastic.Generators/Proptastic.Generators.csproj"
                    OutputItemType="Analyzer" ReferenceOutputAssembly="false" />
</ItemGroup>
<PropertyGroup>
  <ProptasticCoverTool>proptastic-dotnet/src/Proptastic.Cover/bin/Debug/net10.0/proptastic-cover.dll</ProptasticCoverTool>
</PropertyGroup>
<Import Project="proptastic-dotnet/src/Proptastic/buildTransitive/Proptastic.targets" />
```

The library targets `net10.0` and .NET Standard 2.1, the profile Unity compiles against.
`dotnet add package Proptastic` adds it, `dotnet add package Proptastic.FSharp` the F# words,
and its [API reference](https://proptastic.github.io/proptastic-dotnet/) documents every
public declaration of each release. In Unity, the package is `io.proptastic`, in
[unity/](https://github.com/proptastic/proptastic-dotnet/tree/main/unity/).

Region zones are a package of their own, `Proptastic.Zones`, which needs NodaTime 3.3.7 or later
and takes its zones' rules from the tz database that NodaTime bundles. A newer NodaTime can change
what a seed draws in a region zone, so a rerun line reproduces a failure only under the same
NodaTime and tz database, the version its `tzdb` fact names. In F#, the package
`Proptastic.FSharp.Zones` spells them as F# does: `dateTimes () |> Domain.inZones (zones ())`.

## Status

The C# edition keeps the contract, and its first release is 1.4.0. It draws integers of every
width, doubles and floats, booleans, strings, lists, sets, maps and records, shrinks a failure as
every edition does, choice for choice, and prints it as the contract's recorded cases do, byte for
byte. [Editions](https://docs.proptastic.io/editions/) says how far each edition has come, and
[CHANGELOG.md](https://github.com/proptastic/proptastic-dotnet/blob/main/CHANGELOG.md) says what
each release changed; the changes waiting for the next are in
[changes/](https://github.com/proptastic/proptastic-dotnet/tree/main/changes/).

## What a run keeps

A failure's shrunk counterexample is saved, and the property's next run tries it first, before
any random try, until it passes: then it's deleted. It goes in `bin/proptastic/counterexamples/`
in the test project, one folder for every configuration and target framework, or in
`PROPTASTIC_DIR` when that's set; `PROPTASTIC_REPLAY=false` neither replays nor saves one. The
folder is disposable: delete it whenever you like.

Beside it, each property's last event, `events/<name>.json`, and the manifest of every property
run, `properties.json`, as the contract's schemas describe them, so proptastic's CLI and mutastic
can tell properties from plain tests. Test processes running at once take turns writing the
manifest, under a lock on `properties.lock`. `PROPTASTIC_EVENTS=false` writes neither.

Each property also has a corpus, inputs worth trying before any random one, in `.proptastic/corpus/`
beside the test project's `.csproj`. Failing inputs go into it with
`PROPTASTIC_CORPUS_RECORD=true`, and in the `nightly` profile. The first time proptastic makes
`.proptastic/`, it writes a `.gitignore` there that leaves out `corpus/` and `fuzz/`, both caches,
so only `proposals.yaml` and the `.gitignore` itself are committed. `PROPTASTIC_CORPUS` moves the
corpus, or turns it off with `off`.

The project is found from the file the check is called in, walking up to the nearest `.csproj`,
never from the working folder, which `dotnet test` makes the build's output folder. In a
deterministic build (`ContinuousIntegrationBuild`), which writes source paths as `/_/…`, the path
is looked for under each folder above the test assembly. A relative `PROPTASTIC_DIR` or
`PROPTASTIC_CORPUS` is taken from the project's folder.

## What the compiler says

The package carries a Roslyn analyzer, so a few mistakes show at build time, each by its id:

- **PT0001 to PT0012**, errors: an interface marked `[StepBuilder]` that can't be a step builder,
  and why (a generic interface, no step, an overloaded step, a name taken, a generic step, too
  many arguments, …). Each message says what to change.
- **PT0013**, a warning: a property built and never checked, such as
  `ForAll(Lists(Integers())).Example([0, 0]);` with no `.Check(…)`, or a test that returns one, or
  a `Task`, `ValueTask` or F# `Async` of one: `[Fact] public Property<int> Sorts() => ForAll(…)`.
  It runs nothing, so its test passes whatever the code does. End the chain with `.Check(…)`, or
  `|> check (fun … -> …)` in F#; or, if it's meant to be checked later, keep it in a variable or
  return it from a method that isn't a test, which is left alone. It's a warning, so a project that
  treats warnings as errors fails to build on it; to silence it in one place in C#, use
  `#pragma warning disable PT0013` with a comment saying why.
- **PT0014**, a warning: a step that writes a local its lambda captures, or a field of the test
  class, such as `var taken = 0;` then `.Step("next", counter => Record(++taken))`. That state is
  every run's, and no schedule resets it, so the steps answer otherwise when proptastic takes them
  again one at a time, and a run on threads fails for no race. Keep the state in the object
  `Steps(() => …)` makes. It's quiet for the step's own state and locals, a local or field written
  outside a step, and a field of another class. To silence it in one place in C#, use
  `#pragma warning disable PT0014` with a comment saying why.

F# loads no Roslyn analyzer, so for F# (and any language but C#) the package's build step reads the
compiled tests after each build and gives PT0013 for a test that returns a property, and PT0014 for
a step function given to `Steps.step` or `Steps.stepAsync` that writes a ref cell it captures, a
mutable of the test module, a field of the test class or a static mutable, at its file and line.
What a step calls isn't read: a write there is the code under test's. It runs on every build, one
that compiles nothing included, so a warning stays until its code is fixed; it runs whether or not
`ProptasticRewrite` is off. Each is an error where `TreatWarningsAsErrors` or `WarningsAsErrors`
names it, and is left out where `NoWarn` names it; both are with
`<ProptasticUnchecked>false</ProptasticUnchecked>`. A property dropped in the middle of an F# test
is F#'s own warning, FS0020.

## Contributing

Issues and pull requests are welcome. `just start-here` says what the repository is and where things
are, the build's commands are [just](https://just.systems) recipes (`just --list`), and `just check`
runs everything a pull request needs to pass: you need the .NET 10 SDK and just.
[CONTRIBUTING.md](https://github.com/proptastic/proptastic-dotnet/blob/main/CONTRIBUTING.md) says
how to report a bug, set up and make a change.
[AGENTS.md](https://github.com/proptastic/proptastic-dotnet/blob/main/AGENTS.md) has the conventions
the code is held to, and
[contract/](https://github.com/proptastic/proptastic-dotnet/tree/main/contract/) pins proptastic's
contract, the vocabulary and what a failure prints in a form a test checks, for every edition. To
report a vulnerability, see
[SECURITY.md](https://github.com/proptastic/proptastic-dotnet/blob/main/SECURITY.md). Everyone
taking part agrees to the [Code of
Conduct](https://github.com/proptastic/proptastic-dotnet/blob/main/CODE_OF_CONDUCT.md).

## Licence

[Apache License 2.0](https://github.com/proptastic/proptastic-dotnet/blob/main/LICENSE).
