// The F# a page shows beside the C#: Proptastic.Docs.FSharp's properties that fail on purpose,
// each run alone and captured as the C#'s are, under `docs/output/fsharp/`.
using Proptastic.Docs.Support;
using Xunit;

namespace Proptastic.Docs.FSharp;

public class FSharpTests
{
    private const string Project = "Proptastic.Docs.FSharp";

    [Fact]
    public void The_failures_are_the_fsharp_pages() =>
        Failing.Capture(
            "fsharp",
            new("quickstart-first", "Sorting.Tests.SortTests.sort keeps size") { Project = Project },
            new("quickstart-pinned", "Sorting.Tests.SortTests.sort keeps size") { Project = "SortingPinnedFSharp" },
            new("cheatsheet-by-set", "Cheatsheet.CheatsheetTests.by set keeps size") { Project = Project },
            new("stateful-account", "Banking.AccountTests.the balance never goes below zero") { Project = Project },
            new("stateful-pinned", "Banking.AccountTests.a pinned run of steps") { Project = Project },
            new("reading-two-draws", "Reading.ReadingTests.first takes at most the count") { Project = Project },
            new("reading-bool", "Reading.ReadingTests.reversing twice is the list") { Project = Project },
            new("formats-non-canonical", "Formats.FormatsTests.only one text decodes to these bytes") { Project = Project },
            new("formats-paths-checkout", "Formats.FormatsTests.a checkout never writes into .git") { Project = Project });

    [Fact]
    [NeedsLean]
    public void The_lean_failure_is_the_fsharp_pages() =>
        Failing.Capture(
            "fsharp-models",
            new Failing("counter-lean", "Following.CounterLeanTests.the counter follows its Lean model") { Project = Project });

    [Fact]
    public void The_spec_failures_are_the_fsharp_pages()
    {
        Assert.SkipWhen(Tlc.Jar is null, Tlc.Skipped);
        Failing.Capture(
            "fsharp-specs",
            new("counter-spec", "Following.CounterSpecTests.the counter follows its spec") { Project = Project, Under = Tlc.Setting() },
            new("past-the-graph", "Following.CounterSpecTests.the counter follows its spec past the graph") { Project = Project, Under = Tlc.Setting() });
    }

    [Fact]
    public void The_concurrency_failures_are_the_fsharp_pages() =>
        Failing.Capture(
            "fsharp-concurrency",
            new("concurrency-check", "Concurrency.SharedAccountTests.withdrawals at once keep the books") { Project = Project },
            new("concurrency-pinned", "Concurrency.SharedAccountTests.withdrawals at once keep the books, pinned") { Project = Project },
            new("concurrency-follows", "Concurrency.SharedAccountTests.withdrawals at once follow the account one step at a time") { Project = Project });
}
