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

The package holds proptastic built for .NET Standard 2.1, `Plugins/Proptastic.dll` and
`Plugins/Proptastic.Sync.dll`, and the step builder, `Plugins/Analyzers/Proptastic.Generators.dll`,
labelled `RoslynAnalyzer` so Unity runs it on every assembly that references the package. A test
assembly that uses it lists `Proptastic.dll` and `Proptastic.Sync.dll` in its asmdef's
`precompiledReferences`, beside `nunit.framework.dll`.

What differs from .NET 10, and why, is on the guide's Unity page:
<https://docs.proptastic.io/guides/unity/>. In short:

- `Dates()` and `Times()` draw a `DateTime` and a `TimeSpan`, as .NET Standard has no `DateOnly`
  or `TimeOnly`.
- `Integers<T>()` takes any `struct` and refuses one it can't draw when the property runs.
- There's no `Int128`, `UInt128` or `Half` to draw, and no zones.
- The build step that puts switch points in code under test isn't there yet, so a race that
  .NET 10 finds may pass in Unity.
- A failure's `↳` line, the statement of the test it failed at, and its event's `location` need
  the stack's file and line numbers. The editor has them in its Debug code optimisation, its
  default. A player built with IL2CPP has none unless its Player Settings' IL2CPP Stacktrace
  Information is Method Name, File Name, and Line Number
  (`PlayerSettings.SetIl2CppStacktraceInformation(target, Il2CppStacktraceInformation.MethodFileLineNumber)`).
