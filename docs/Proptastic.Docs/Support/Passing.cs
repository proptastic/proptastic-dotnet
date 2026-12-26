// A page's property that passes and prints: it runs alone in a child process, `dotnet test
// --output detailed` as a reader runs it to see a pass's lines, and what it printed is held to
// `docs/output/<page>/<name>.txt`, but for the seconds a `slow` warning took (Seconds). A capture
// of the page's that no test here makes fails, so one can't go stale.
using Xunit;

namespace Proptastic.Docs.Support;

/// <summary>Properties that pass, run for a page, and what each printed.</summary>
internal static class Passing
{
    /// <summary>
    /// Runs each of <paramref name="passing"/> alone and holds what <c>dotnet test --output
    /// detailed</c> printed of its pass to <c>docs/output/&lt;page&gt;/&lt;name&gt;.txt</c>, and in
    /// colour to <c>&lt;name&gt;.ansi</c> where it's <see cref="Failing.Coloured"/>.
    /// </summary>
    internal static void Capture(string page, params Failing[] passing)
    {
        var kept = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (property, name) in passing.SelectMany(Failing.Runs))
        {
            var printed = Child.Run(property, left: null, detailed: true);
            var block = Printed.Pass(printed, property.Shown ?? property.Test);
            Assert.True(block is not null, $"{page}/{name} didn't pass and print alone, so a page can't show it:\n{printed}");
            var file = Path.Combine(DocsFolder.Output, page, name);
            var shown = Printed.Masked(name.EndsWith(".ansi", StringComparison.Ordinal) ? Printed.Escaped(block!) : block!);
            DocsFolder.Hold(file, Seconds.Kept(DocsFolder.Read(file), shown), $"output/{page}/{name}");
            kept.Add(name);
        }
        DocsFolder.Stale(page, kept);
    }
}
