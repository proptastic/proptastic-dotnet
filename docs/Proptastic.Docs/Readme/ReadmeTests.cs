// The repository's README: the first C# a reader sees, so it must compile, run and fail as it says.
// Each of its C# blocks is marked with where it comes from, and held to it: `<!-- snippet: a b -->`,
// those snippets, a blank line between, without the docs' marks (Marks); and a text block under
// `<!-- capture: docs/output/page/name.txt -->`, that capture.
using System.Text.RegularExpressions;
using Proptastic.Docs.Support;
using Xunit;

namespace Proptastic.Docs.Readme;

public partial class ReadmeTests
{
    /// <summary>The pages held, from the repository's root.</summary>
    public static TheoryData<string> Pages => ["README.md"];

    [Theory]
    [MemberData(nameof(Pages))]
    public void Each_snippet_block_is_its_snippets(string page)
    {
        var snippets = Snippets.All();
        foreach (var (block, names) in Marked("snippet", page))
        {
            var named = names.Split(' ').Select(name =>
                snippets.TryGetValue(name, out var found) ? found : throw new InvalidOperationException($"{page}: no snippet {name}"));
            Assert.True(block.Body == Marks.Stripped(string.Join('\n', named)), $"{page}'s block of {names}:\n{block.Body}");
        }
    }

    [Theory]
    [MemberData(nameof(Pages))]
    public void Each_capture_block_is_its_capture(string page)
    {
        foreach (var (block, path) in Marked("capture", page))
        {
            var capture = DocsFolder.Read(Path.Combine(DocsFolder.Repository, path));
            Assert.True(capture.Length > 0, $"{page}: no capture {path}");
            Assert.True(block.Body == capture, $"{page}'s block of {path}:\n{block.Body}");
        }
    }

    [Theory]
    [MemberData(nameof(Pages))]
    public void Every_csharp_block_is_marked(string page)
    {
        foreach (var block in Blocks(page).Where(block => block.Language == "csharp"))
        {
            Assert.True(block.Marker is not null, $"{page}: a C# block no test holds:\n{block.Body}");
        }
    }

    /// <summary>A fenced block: the marker above it, if any, its language, and its lines.</summary>
    private sealed record Block(string? Marker, string Language, string Body);

    /// <summary>The page's blocks marked <paramref name="kind"/>, each with what its marker names.</summary>
    private static IEnumerable<(Block Block, string Named)> Marked(string kind, string page) =>
        Blocks(page)
            .Where(block => block.Marker?.StartsWith($"{kind}: ", StringComparison.Ordinal) == true)
            .Select(block => (block, block.Marker![(kind.Length + 2)..]));

    /// <summary>The page's fenced blocks, in order.</summary>
    private static List<Block> Blocks(string page)
    {
        var found = new List<Block>();
        string? marker = null;
        (string Fence, List<string> Lines)? open = null;
        foreach (var line in File.ReadAllText(Path.Combine(DocsFolder.Repository, page)).ReplaceLineEndings("\n").Split('\n'))
        {
            if (open is { } block)
            {
                if (line != "```")
                {
                    block.Lines.Add(line);
                    continue;
                }
                found.Add(new(marker, block.Fence.Split(' ')[0], string.Join('\n', block.Lines) + "\n"));
                (marker, open) = (null, null);
            }
            else
            {
                (marker, open) = Outside(line, marker);
            }
        }
        return found;
    }

    /// <summary>What <paramref name="line"/>, outside a block, starts: the marker of the block after it, or a block.</summary>
    private static (string? Marker, (string Fence, List<string> Lines)? Open) Outside(string line, string? marker) =>
        Comment().Match(line) is { Success: true } comment ? (comment.Groups["marker"].Value, null)
        : line.StartsWith("```", StringComparison.Ordinal) ? (marker, (line[3..], []))
        : (marker, null);

    [GeneratedRegex("^<!-- (?<marker>.+) -->$")]
    private static partial Regex Comment();
}
