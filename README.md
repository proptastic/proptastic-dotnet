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
now .NET, built to the one contract every edition keeps. It is new: nothing is released yet, and
the shape below is provisional until its names are decided.

```csharp
using static Proptastic.Proptastic;

[Fact]
public void SortKeepsSize()
{
    ForAll(Lists(Integers()))
        .Example([0, 0])
        .Check(xs => Assert.Equal(xs.Count, Sort(xs).Count));
}
```

## Building

You need the .NET 10 SDK and [just](https://just.systems).

```sh
just setup
just check
```

## Licence

Apache 2.0: see [LICENSE](LICENSE).
