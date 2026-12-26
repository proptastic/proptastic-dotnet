// A page's property that fails on purpose (FailsOnPurpose) runs alone in a child process, `dotnet
// test` as a reader runs it, and what it printed of the failure is held to
// `docs/output/<page>/<name>.txt`. A capture of the page's that no test here makes fails, so one
// can't go stale.
using Xunit;

namespace Proptastic.Docs.Support;

/// <summary>One property that fails on purpose, run for a page.</summary>
/// <param name="Name">The capture's name: a page shows it as <c>&lt;page&gt;/&lt;name&gt;</c>.</param>
/// <param name="Test">The test, by its full name: <c>Sorting.Tests.SortTests.SortKeepsSize</c>.</param>
/// <param name="Seed">The seed it runs with.</param>
internal sealed record Failing(string Name, string Test, string Seed = "0x5eed")
{
    /// <summary>
    /// The name <c>dotnet test</c> shows it by, where its framework gives it one of its own, such as
    /// xUnit's <c>DisplayName</c>; else its full name.
    /// </summary>
    internal string? Shown { get; init; }

    /// <summary>The docs' project it's in, a folder of <c>docs/</c>: this one, or the F# beside it.</summary>
    internal string Project { get; init; } = "Proptastic.Docs";

    /// <summary>The variables it runs under, beyond the seed's.</summary>
    internal IReadOnlyDictionary<string, string> Under { get; init; } = new Dictionary<string, string>();

    /// <summary>
    /// Whether it's captured in colour too, as a terminal 80 columns wide shows it, beside the plain
    /// capture: <c>&lt;name&gt;.ansi</c>, its escapes kept, which the export has under <c>coloured</c>.
    /// </summary>
    internal bool Coloured { get; init; }

    /// <summary>It, run in colour at 80 columns, as a terminal shows it.</summary>
    internal Failing InColour() =>
        Narrow() with { Under = new Dictionary<string, string>(Narrow().Under) { ["PROPTASTIC_COLOR"] = "always" } };

    /// <summary>It, run 80 columns wide, as the page's code column and a terminal show it.</summary>
    internal Failing Narrow() =>
        this with { Under = new Dictionary<string, string>(Under) { ["COLUMNS"] = "80" } };

    /// <summary>
    /// Each run <paramref name="property"/> is captured from, and the file each is held to: the
    /// plain run's <c>&lt;name&gt;.txt</c>, and where it's <see cref="Coloured"/>, the coloured
    /// run's <c>&lt;name&gt;.ansi</c>. A coloured capture's plain run is 80 columns wide too, so the
    /// two say the same, wrapped the same: the colour is all they differ by (ExportTests).
    /// </summary>
    internal static IEnumerable<(Failing Run, string File)> Runs(Failing property)
    {
        if (!property.Coloured)
        {
            yield return (property, $"{property.Name}.txt");
            yield break;
        }
        yield return (property.Narrow(), $"{property.Name}.txt");
        yield return (property.InColour(), $"{property.Name}.ansi");
    }

    /// <summary>
    /// Runs each of <paramref name="failing"/> alone and holds what <c>dotnet test</c> printed of its
    /// failure to <c>docs/output/&lt;page&gt;/&lt;name&gt;.txt</c>, and in colour to
    /// <c>&lt;name&gt;.ansi</c> where it's <see cref="Coloured"/>.
    /// </summary>
    internal static void Capture(string page, params Failing[] failing)
    {
        var kept = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (property, name) in failing.SelectMany(Runs))
        {
            var printed = Child.Run(property);
            var block = Printed.Failure(printed, property.Shown ?? property.Test);
            Assert.True(block is not null, $"{page}/{name} didn't fail alone, so a page can't show it:\n{printed}");
            DocsFolder.Hold(Path.Combine(DocsFolder.Output, page, name), Printed.Masked(block!), $"output/{page}/{name}");
            kept.Add(name);
        }
        DocsFolder.Stale(page, kept);
    }
}
