// The files a run leaves, as the files page shows them: what the bank's failing property wrote, its
// counterexample, its event, the manifest and its corpus entry, each held to what a run writes now.
// An event's run id, start and duration differ every run, so they're kept as the shown file has
// them; the rest is held exactly. The JSON is laid out over lines, as every edition's tab shows it.
using System.Text.Json.Nodes;
using Proptastic.Docs.Support;
using Xunit;

namespace Banking;

public class RunFilesTests
{
    private const string Page = "bank-account-files";

    /// <summary>The name of the property's every file and folder, as the page's titles show it.</summary>
    private const string Named = "Banking.BankAccountTests_ATransferWithAFeeKeepsTheTotal-c088cdf4";

    /// <summary>What differs from run to run in an event, so is kept as the shown file has it.</summary>
    private static readonly string[] EachRun = ["run", "started", "durationMs"];

    [Fact]
    public void The_files_shown_are_what_a_run_writes()
    {
        var corpus = Directory.CreateTempSubdirectory("proptastic-docs-corpus-");
        try
        {
            var failing = new Failing("files", "Banking.BankAccountTests.ATransferWithAFeeKeepsTheTotal", "0x4f1c2a9e7b3d5f60")
            {
                Under = RecordingIn(corpus.FullName),
            };
            var shown = new Dictionary<string, string>(StringComparer.Ordinal);
            Child.Run(failing, folder => shown = Written(folder));
            shown["corpus-entry"] = File.ReadAllText(Entry(corpus.FullName));
            foreach (var (name, text) in shown)
            {
                DocsFolder.Hold(Path.Combine(DocsFolder.Output, Page, name + ".txt"), text, $"output/{Page}/{name}.txt");
            }
            DocsFolder.Stale(Page, shown.Keys.Select(name => name + ".txt").ToHashSet(StringComparer.Ordinal));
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
        var shown = DocsFolder.Read(Path.Combine(DocsFolder.Output, Page, "event.txt"));
        if (shown.Length > 0 && JsonNode.Parse(shown) is JsonObject before)
        {
            foreach (var key in EachRun)
            {
                @event[key] = before[key]?.DeepClone();
            }
        }
        return @event;
    }

    /// <summary>
    /// <paramref name="json"/> with each <c>\r\n</c> its strings hold as <c>\n</c>: xUnit ends its
    /// message's lines as the system does, so the event's assertion says <c>\r\n</c> on Windows,
    /// and the page shows one event.
    /// </summary>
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
