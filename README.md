# proptastic for C#

*Say what must hold for every input, and proptastic finds the input where it doesn't.*

[![CI](https://github.com/proptastic/proptastic-dotnet/actions/workflows/ci.yml/badge.svg)](https://github.com/proptastic/proptastic-dotnet/actions/workflows/ci.yml)
[![Docs](https://img.shields.io/badge/docs-docs.proptastic.io-blue)](https://docs.proptastic.io/)
[![Licence](https://img.shields.io/badge/licence-Apache%202.0-blue)](LICENSE)

An example-based test checks the inputs you thought of, and the bug is often in one you didn't.
A property says what must hold for every input, and proptastic draws input after input, shrinks a
failure to the smallest input that still fails, prints the line that pins it as an example, and
gives you the seed that replays it.

This is the C# edition of proptastic, one library with one vocabulary across Java, Rust, Swift and
now .NET, built to the one contract every edition keeps. It is new: nothing is released yet.

```csharp
using static Proptastic.Properties;

[Fact]
public void SortKeepsSize()
{
    ForAll(Lists(Integers()))
        .Example([0, 0])
        .Check(xs => Assert.Equal(xs.Count, Sort(xs).Count));
}
```

A check that awaits is awaited in turn:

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

## What a run keeps

A failure's shrunk counterexample is saved, and the property's next run tries it first, before
any random try, until it passes: then it's deleted. It goes in `bin/proptastic/counterexamples/`
in the test project, one folder for every configuration and target framework, or in
`PROPTASTIC_DIR` when that's set; `PROPTASTIC_REPLAY=false` neither replays nor saves one. The
folder is disposable: delete it whenever you like.

## Building

You need the .NET 10 SDK and [just](https://just.systems).

```sh
just setup
just check
```

## Licence

Apache 2.0: see [LICENSE](LICENSE).
