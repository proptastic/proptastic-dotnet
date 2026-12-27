// What proptastic's docs site shows for C#, in one file: `docs/csharp.json`, each snippet by name
// and each capture by `<page>/<name>`, which proptastic pins at a commit (its
// `scripts/pin-csharp.sh`), as it pins the Rust and Swift editions'. So the site shows only C#
// that compiles and runs here, and only what it printed. `just docs-output` writes the file again.
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using Xunit;

namespace Proptastic.Docs.Support;

public partial class ExportTests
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
            ["outputs"] = Aliased(With(Captures("txt"), UnityCaptures())),
            ["snippets"] = Aliased(Shown(Snippets.All())),
        };
        var json = JsonSerializer.Serialize(export, Written).ReplaceLineEndings("\n") + "\n";
        DocsFolder.Hold(Path.Combine(DocsFolder.Root, "csharp.json"), json, "csharp.json");
    }

    [Fact]
    public void No_snippet_shows_the_docs_own_marks()
    {
        var marked = Shown(Snippets.All())
            .Where(snippet => snippet.Value.Contains("FailsOnPurpose", StringComparison.Ordinal) || snippet.Value.Contains("NeedsTlc", StringComparison.Ordinal))
            .Select(snippet => snippet.Key)
            .ToList();
        Assert.True(marked.Count == 0, $"a reader would copy a mark that doesn't compile for them; put it beside the test's Fact, [Fact, FailsOnPurpose(…)]:\n{string.Join('\n', marked)}");
    }

    /// <summary>
    /// Each snippet as a page shows it: without the docs' marks, which a reader's project hasn't.
    /// A mark sits beside the test's Fact, so leaving it out moves no line.
    /// </summary>
    private static SortedDictionary<string, string> Shown(SortedDictionary<string, string> snippets) =>
        new(snippets.ToDictionary(snippet => snippet.Key, snippet => Marks.Stripped(snippet.Value)), StringComparer.Ordinal);

    [Fact]
    public void Each_coloured_capture_is_its_plain_one_in_colour()
    {
        var plain = With(Captures("txt"), UnityCaptures());
        var differing = Captures("ansi")
            .Where(coloured => !plain.TryGetValue(coloured.Key, out var text) || Escapes().Replace(coloured.Value, "") != text)
            .Select(coloured => coloured.Key)
            .ToList();
        Assert.True(differing.Count == 0, $"stripped of its colour, each isn't its plain capture:\n{string.Join('\n', differing)}");
    }

    /// <summary>A terminal's colour escapes, <c>ESC [ … m</c>.</summary>
    [GeneratedRegex("\u001b\\[[0-9;]*m")]
    private static partial Regex Escapes();

    [Fact]
    public void Every_snippet_fits_the_page()
    {
        var wide = Snippets.All()
            .SelectMany(snippet => snippet.Value.Split('\n').Where(line => line.Length > Snippets.Width).Select(line => $"{snippet.Key}: {line}"))
            .ToList();
        Assert.True(wide.Count == 0, $"wider than {Snippets.Width}:\n{string.Join('\n', wide)}");
    }

    /// <summary>
    /// The F# twins written before a twin's name was the C#'s with <c>fsharp-</c> before a snippet's
    /// and <c>fsharp/</c> before a capture's: each is kept under the name a page already shows it by,
    /// and under the name the site finds a twin by.
    /// </summary>
    private static readonly SortedDictionary<string, string> Twins = new(StringComparer.Ordinal)
    {
        ["fsharp-big-counter-spec"] = "fsharp-big-counter-follows",
        ["fsharp-following-batched-counter"] = "fsharp-batched-counter",
        ["fsharp-split"] = "fsharp-bill",
        ["fsharp/formats/base64-non-canonical"] = "fsharp/formats-non-canonical",
        ["fsharp/formats/paths-checkout"] = "fsharp/formats-paths-checkout",
        ["fsharp/counter-lean/follows"] = "fsharp-models/counter-lean",
        ["fsharp/counter-spec/follows"] = "fsharp-specs/counter-spec",
        ["fsharp/counter-spec/past-the-graph"] = "fsharp-specs/past-the-graph",
        ["fsharp/cheatsheet/by-set"] = "fsharp/cheatsheet-by-set",
        ["fsharp/quickstart/agent"] = "fsharp/quickstart-agent",
        ["fsharp/quickstart/first"] = "fsharp/quickstart-first",
        ["fsharp/quickstart/pinned"] = "fsharp/quickstart-pinned",
    };

    /// <summary><paramref name="found"/> with each of <see cref="Twins"/> it has, under its twin's name too.</summary>
    private static SortedDictionary<string, string> Aliased(SortedDictionary<string, string> found)
    {
        foreach (var (twin, name) in Twins.Where(alias => found.ContainsKey(alias.Value)))
        {
            Assert.False(found.ContainsKey(twin), $"{twin} is written now: take it out of the twins");
            found[twin] = found[name];
        }
        return found;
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
