// The F# twins of the shrinking, seeds, corpus and counterexamples pages: Proptastic.Docs.FSharp's
// properties that fail on purpose, each run alone and captured as the C#'s are, under
// `docs/output/fsharp/<page>/`; and the files the F# bank's failing property leaves, as
// RunFilesTests holds the C#'s.
using System.Text.Json.Nodes;
using Proptastic.Docs.Support;
using Xunit;

namespace Proptastic.Docs.FSharp;

public class ConceptsCTests
{
    private const string Project = "Proptastic.Docs.FSharp";

    /// <summary>The F# bank's files' page, as RunFilesTests' is the C#'s.</summary>
    private const string Files = "fsharp/bank-account-files";

    /// <summary>The name of the property's every file and folder, as the page's titles show it.</summary>
    private const string Named = "Banking.BankAccountTests_a_transfer_with_a_fee_keeps_the_total-10cb7fae";

    /// <summary>What differs from run to run in an event, so is kept as the shown file has it.</summary>
    private static readonly string[] EachRun = ["run", "started", "durationMs"];

    [Fact]
    public void The_failures_are_the_shrinking_pages() =>
        Failing.Capture(
            "fsharp/shrinking",
            new("as-found", "Concepts.ShrinkingTests.a small basket costs under a hundred")
            {
                Project = Project,
                Under = new Dictionary<string, string> { ["PROPTASTIC_SHRINK"] = "false" },
            },
            new("shrunk", "Concepts.ShrinkingTests.a small basket costs under a hundred") { Project = Project },
            new("a-short-name", "Concepts.ShrinkingTests.a name fits the field") { Project = Project },
            new("flaky", "Concepts.ShrinkingTests.the cache answers the list price") { Project = Project });

    [Fact]
    public void The_failures_are_the_seeds_pages() =>
        Failing.Capture(
            "fsharp/seeds",
            new("a-decimal-seed", "Concepts.SeedsTests.a decimal seed", "12345") { Project = Project },
            new("rerun-with-the-cli", "Reading.ReadingTests.a basket costs under a thousand")
            {
                Project = Project,
                Under = new Dictionary<string, string> { ["PROPTASTIC_COMMANDS"] = "proptastic" },
            });

    [Fact]
    public void The_files_shown_are_what_a_run_writes()
    {
        var corpus = Directory.CreateTempSubdirectory("proptastic-docs-corpus-");
        try
        {
            var failing = new Failing("files", "Banking.BankAccountTests.a transfer with a fee keeps the total", "0x4f1c2a9e7b3d5f60")
            {
                Project = Project,
                Under = RecordingIn(corpus.FullName),
            };
            var shown = new Dictionary<string, string>(StringComparer.Ordinal);
            Child.Run(failing, folder => shown = Written(folder));
            shown["corpus-entry"] = File.ReadAllText(Entry(corpus.FullName));
            foreach (var (name, text) in shown)
            {
                DocsFolder.Hold(Path.Combine(DocsFolder.Output, Files, name + ".txt"), text, $"output/{Files}/{name}.txt");
            }
            DocsFolder.Stale(Files, shown.Keys.Select(name => name + ".txt").ToHashSet(StringComparer.Ordinal));
        }
        finally
        {
            corpus.Delete(recursive: true);
        }
    }

    /// <summary>The settings a run records its counterexample under, in the corpus at <paramref name="corpus"/>.</summary>
    private static Dictionary<string, string> RecordingIn(string corpus) => new()
    {
        ["PROPTASTIC_CORPUS"] = corpus,
        ["PROPTASTIC_CORPUS_RECORD"] = "true",
    };

    /// <summary>The counterexample, the manifest and the event the run wrote in <paramref name="folder"/>, as the page shows each.</summary>
    private static Dictionary<string, string> Written(string folder)
    {
        var saved = Only(Path.Combine(folder, "counterexamples"));
        Assert.Equal(Named + ".txt", Path.GetFileName(saved));
        var events = Only(Path.Combine(folder, "events"));
        Assert.Equal(Named + ".json", Path.GetFileName(events));
        return new(StringComparer.Ordinal)
        {
            ["counterexample"] = File.ReadAllText(saved),
            ["manifest"] = LaidOut.Json(JsonNode.Parse(File.ReadAllText(Path.Combine(folder, "properties.json")))),
            ["event"] = LaidOut.Json(KeptFromTheShown(JsonNode.Parse(Unix(File.ReadAllText(events)))!.AsObject())),
        };
    }

    /// <summary><paramref name="event"/>, its run id, start and duration those of the file shown, if there is one.</summary>
    private static JsonObject KeptFromTheShown(JsonObject @event)
    {
        var shown = DocsFolder.Read(Path.Combine(DocsFolder.Output, Files, "event.txt"));
        if (shown.Length > 0 && JsonNode.Parse(shown) is JsonObject before)
        {
            foreach (var key in EachRun)
            {
                @event[key] = before[key]?.DeepClone();
            }
        }
        return @event;
    }

    /// <summary><paramref name="json"/> with each <c>\r\n</c> its strings hold as <c>\n</c>, as RunFilesTests has it.</summary>
    private static string Unix(string json) => json.Replace("\\r\\n", "\\n", StringComparison.Ordinal);

    /// <summary>The one file in <paramref name="folder"/>.</summary>
    private static string Only(string folder) => Assert.Single(Directory.GetFiles(folder));

    /// <summary>The corpus's one entry, in the property's folder: a file that isn't its <c>property.txt</c>.</summary>
    private static string Entry(string corpus)
    {
        var entry = Assert.Single(
            Directory.GetFiles(corpus, "*", SearchOption.AllDirectories),
            file => Path.GetFileName(file) != "property.txt");
        Assert.Equal(Named, Path.GetFileName(Path.GetDirectoryName(entry)));
        return entry;
    }
}
