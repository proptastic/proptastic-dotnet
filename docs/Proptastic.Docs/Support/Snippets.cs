// The snippets a page shows: each the code between `// snippet: <name>` and `// end snippet` in a
// C# or F# file of the docs, moved left as far as its lines all go.
using Xunit;

namespace Proptastic.Docs.Support;

/// <summary>Every snippet in the docs' C# files, by name.</summary>
internal static class Snippets
{
    /// <summary>The widest a snippet's line may be: what a page's code column shows without scrolling.</summary>
    internal const int Width = 80;

    private const string Start = "// snippet: ";
    private const string End = "// end snippet";

    /// <summary>Every snippet, by name.</summary>
    internal static SortedDictionary<string, string> All()
    {
        var snippets = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var file in Sources())
        {
            Regions(File.ReadAllText(file), file, snippets);
        }
        return snippets;
    }

    /// <summary>
    /// The C# and F# files snippets may be in: the docs' own, but for a build's and this folder's
    /// support; and the Unity guide's, which Unity compiles and runs (<c>just unity-test</c>).
    /// </summary>
    private static IEnumerable<string> Sources() =>
        Directory.EnumerateFiles(DocsFolder.Root, "*.*", SearchOption.AllDirectories)
            .Where(path => Path.GetExtension(path) is ".cs" or ".fs")
            .Where(path => !Segments(path).Any(segment => segment is "bin" or "obj" or "Support"))
            .Concat(Directory.EnumerateFiles(DocsFolder.UnityGuide, "*.cs"))
            .Order(StringComparer.Ordinal);

    private static string[] Segments(string path) =>
        Path.GetRelativePath(DocsFolder.Root, path).Split(Path.DirectorySeparatorChar);

    /// <summary>Each snippet in <paramref name="text"/> added to <paramref name="snippets"/> by name.</summary>
    private static void Regions(string text, string file, SortedDictionary<string, string> snippets)
    {
        (string Name, List<string> Lines)? open = null;
        foreach (var line in text.Split('\n'))
        {
            var trimmed = line.TrimStart(' ').TrimEnd('\r');
            if (open is { } region)
            {
                if (trimmed != End)
                {
                    region.Lines.Add(line.TrimEnd('\r'));
                    continue;
                }
                Assert.False(snippets.ContainsKey(region.Name), $"two snippets named {region.Name}");
                snippets[region.Name] = Dedented(region.Lines);
                open = null;
            }
            else if (trimmed.StartsWith(Start, StringComparison.Ordinal))
            {
                open = (trimmed[Start.Length..], []);
            }
        }
        Assert.True(open is null, $"{file} has a snippet with no end");
    }

    /// <summary>
    /// <paramref name="lines"/> moved left as far as they all go, each without trailing spaces, the
    /// blank lines at the end taken off.
    /// </summary>
    internal static string Dedented(IReadOnlyList<string> lines)
    {
        var indent = lines.Where(line => line.Trim().Length > 0)
            .Select(line => line.Length - line.TrimStart(' ').Length)
            .DefaultIfEmpty(0)
            .Min();
        var body = lines.Select(line => line[Math.Min(indent, line.Length - line.TrimStart(' ').Length)..].TrimEnd());
        return string.Join('\n', body).TrimEnd('\n') + "\n";
    }
}
