# proptastic for Unity

Property-based testing in a Unity test: `ForAll(…).Check(…)` inside a plain NUnit `[Test]`, the
counterexample shrunk to its simplest and printed with a line that pins it.

```csharp
using NUnit.Framework;
using static Proptastic.Properties;

public class InventoryTests
{
    [Test]
    public void Adding_then_removing_leaves_the_count()
    {
        var counts = Integers().AtLeast(0).AtMost(99);
        var added = Integers().AtLeast(1).AtMost(10);
        ForAll(counts, added).Check((count, more) =>
        {
            var inventory = new Inventory(count);
            inventory.Add(more);
            inventory.Remove(more);
            Assert.AreEqual(count, inventory.Count);
        });
    }
}
```

## Installing

Each release on GitHub has the package as a tarball, `io.proptastic-X.Y.Z.tgz`, beside the
optional zones package, `io.proptastic.zones-X.Y.Z.tgz`:
<https://github.com/proptastic/proptastic-dotnet/releases>. Download it, then in Unity open
**Window › Package Manager**, choose **+ › Install package from tarball…**, and pick the file.
Unity copies nothing: it refers to the tarball where it is, so keep it in the project, say under
`Packages/`, and commit it, so every clone finds it. For zones, install `io.proptastic` first,
then `io.proptastic.zones` the same way. The package needs Unity 6 or later.

## What's in it

The package holds proptastic built for .NET Standard 2.1, `Plugins/Proptastic.dll` and
`Plugins/Proptastic.Sync.dll`; the step builder, `Plugins/Analyzers/Proptastic.Generators.dll`,
labelled `RoslynAnalyzer` so Unity runs it on every assembly that references the package; and the
post-processor that gives switch points, `Editor/CodeGen`, `Editor/Proptastic.Editor` and
`Plugins/Editor/Proptastic.Unity.dll`, which needs Unity's `com.unity.nuget.mono-cecil`. A test
assembly that uses it lists `Proptastic.dll` and `Proptastic.Sync.dll` in its asmdef's
`precompiledReferences`, beside `nunit.framework.dll`.

What differs from .NET 10, and why, is on the guide's Unity page:
<https://docs.proptastic.io/guides/unity/>. In short:

- `Dates()` and `Times()` draw a `DateTime` and a `TimeSpan`, as .NET Standard has no `DateOnly`
  or `TimeOnly`.
- `Integers<T>()` takes any `struct` and refuses one it can't draw when the property runs.
- There's no `Int128`, `UInt128` or `Half` to draw, and no zones.
- Steps on threads, `.Threads(n)`, run in the editor. The package's post-processor,
  `Unity.Proptastic.CodeGen`, gives what the editor compiles switch points, as the build step
  does after `dotnet build`: every test assembly that references proptastic, and the project's
  assemblies those tests reference, which the package's editor script lists in
  `Library/Proptastic/CodeUnderTest.txt`. Before the editor has first compiled that script, the
  list can't be read, a test assembly's compile warns, and only code compiled with
  `PROPTASTIC_SWITCH_POINTS` defined gets them; the script then compiles the scripts again. An
  assembly compiled with `PROPTASTIC_NO_SWITCH_POINTS` defined is kept as compiled, and tests
  kept so switch only at `Proptastic.Sync`'s locks and atomics. A player's assemblies are never
  rewritten, and steps on threads refuse to run there.
- A failure's `↳` line, the statement of the test it failed at, and its event's `location` need
  the stack's file and line numbers. The editor has them in its Debug code optimisation, its
  default. A player built with IL2CPP has none unless its Player Settings' IL2CPP Stacktrace
  Information is Method Name, File Name, and Line Number
  (`PlayerSettings.SetIl2CppStacktraceInformation(target, Il2CppStacktraceInformation.MethodFileLineNumber)`).
