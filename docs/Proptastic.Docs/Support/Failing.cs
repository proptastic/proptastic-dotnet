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
    /// Runs each of <paramref name="failing"/> alone and holds what <c>dotnet test</c> printed of its
    /// failure to <c>docs/output/&lt;page&gt;/&lt;name&gt;.txt</c>.
    /// </summary>
    internal static void Capture(string page, params Failing[] failing)
    {
        var kept = new HashSet<string>(StringComparer.Ordinal);
        foreach (var property in failing)
        {
            var printed = Child.Run(property);
            var block = Printed.Failure(printed, property.Shown ?? property.Test);
            Assert.True(block is not null, $"{page}/{property.Name} didn't fail alone, so a page can't show it:\n{printed}");
            var name = $"{property.Name}.txt";
            DocsFolder.Hold(Path.Combine(DocsFolder.Output, page, name), Printed.Masked(block!), $"output/{page}/{name}");
            kept.Add(name);
        }
        DocsFolder.Stale(page, kept);
    }
}
