// What proptastic's docs site shows for C#, in one file: `docs/csharp.json`, each snippet by name
// and each capture by `<page>/<name>`, which proptastic pins at a commit (its
// `scripts/pin-csharp.sh`), as it pins the Rust and Swift editions'. So the site shows only C#
// that compiles and runs here, and only what it printed. `just docs-output` writes the file again.
using System.Text.Encodings.Web;
using System.Text.Json;
using Xunit;

namespace Proptastic.Docs.Support;

public class ExportTests
{
    private static readonly JsonSerializerOptions Written = new()
    {
        WriteIndented = true,
        IndentSize = 2,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    [Fact]
    public void The_export_is_every_snippet_and_capture()
    {
        var export = new SortedDictionary<string, SortedDictionary<string, string>>(StringComparer.Ordinal)
        {
            ["coloured"] = Captures("ansi"),
            ["outputs"] = With(Captures("txt"), UnityCaptures()),
            ["snippets"] = Snippets.All(),
        };
        var json = JsonSerializer.Serialize(export, Written).ReplaceLineEndings("\n") + "\n";
        DocsFolder.Hold(Path.Combine(DocsFolder.Root, "csharp.json"), json, "csharp.json");
    }

    [Fact]
    public void Every_snippet_fits_the_page()
    {
        var wide = Snippets.All()
            .SelectMany(snippet => snippet.Value.Split('\n').Where(line => line.Length > Snippets.Width).Select(line => $"{snippet.Key}: {line}"))
            .ToList();
        Assert.True(wide.Count == 0, $"wider than {Snippets.Width}:\n{string.Join('\n', wide)}");
    }

    /// <summary>
    /// What the Unity guide's properties printed in Unity, by <c>unity/&lt;name&gt;</c>: held there
    /// by the guide's tests, as <c>dotnet test</c> can't run them.
    /// </summary>
    private static SortedDictionary<string, string> UnityCaptures() =>
        new(Directory.EnumerateFiles(DocsFolder.UnityCaptures, "*.txt")
                .ToDictionary(file => $"unity/{Path.GetFileNameWithoutExtension(file)}", File.ReadAllText),
            StringComparer.Ordinal);

    /// <summary><paramref name="captures"/> with <paramref name="more"/>, whose names a docs page's can't be.</summary>
    private static SortedDictionary<string, string> With(SortedDictionary<string, string> captures, SortedDictionary<string, string> more)
    {
        foreach (var (name, text) in more)
        {
            Assert.False(captures.ContainsKey(name), $"docs/output has {name}, which is the Unity guide's");
            captures[name] = text;
        }
        return captures;
    }

    /// <summary>Each capture under <c>docs/output/</c> with the extension <paramref name="kind"/>, by <c>&lt;page&gt;/&lt;name&gt;</c>.</summary>
    private static SortedDictionary<string, string> Captures(string kind)
    {
        var found = new SortedDictionary<string, string>(StringComparer.Ordinal);
        if (!Directory.Exists(DocsFolder.Output))
        {
            return found;
        }
        foreach (var file in Directory.EnumerateFiles(DocsFolder.Output, $"*.{kind}", SearchOption.AllDirectories))
        {
            var name = Path.GetRelativePath(DocsFolder.Output, file).Replace(Path.DirectorySeparatorChar, '/');
            found[name[..^(kind.Length + 1)]] = File.ReadAllText(file);
        }
        return found;
    }
}
