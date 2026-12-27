// The F# a page shows beside the C#: Proptastic.Docs.FSharp's properties that fail on purpose,
// each run alone and captured as the C#'s are, under `docs/output/fsharp/`.
using Proptastic.Docs.Support;
using Xunit;

namespace Proptastic.Docs.FSharp;

public class FSharpTests
{
    private const string Project = "Proptastic.Docs.FSharp";

    /// <summary>The F# quickstart's test file as its step 1 has a reader type it, where its failure is captured.</summary>
    private const string First = "SortingFirstFSharp";

    [Fact]
    public void The_failures_are_the_fsharp_pages()
    {
        // the quickstart's file as typed, then after its step 4, so a failure names a reader's lines
        Typed.Hold(First, "SortTests.fs", Typed.Joined("fsharp-quickstart-test", "fsharp-quickstart-property", "fsharp-quickstart-keeps-size"));
        Typed.Hold("SortingPinnedFSharp", "SortTests.fs", Typed.Joined("fsharp-quickstart-test", "fsharp-quickstart-property", "fsharp-quickstart-pinned"));
        Failing.Capture(
            "fsharp",
            new("quickstart-first", "Sorting.Tests.SortTests.sort keeps size") { Project = First, Coloured = true },
            new("quickstart-agent", "Sorting.Tests.SortTests.sort keeps size")
            {
                Project = First,
                Under = new Dictionary<string, string> { ["PROPTASTIC_AGENT"] = "1" },
            },
            new("bill-failure", "Billing.BillTests.splitting a bill keeps every cent", "0x3a9b3a170143cbac") { Project = Project, Coloured = true },
            new("calendar-every-case", "HowSure.LeapYearTests.every case") { Project = Project, Coloured = true },
            new("quickstart-pinned", "Sorting.Tests.SortTests.sort keeps size") { Project = "SortingPinnedFSharp" },
            new("cheatsheet-by-set", "Cheatsheet.CheatsheetTests.by set keeps size") { Project = Project },
            new("stateful-account", "Banking.AccountTests.the balance never goes below zero") { Project = Project },
            new("stateful-pinned", "Banking.AccountTests.a pinned run of steps") { Project = Project },
            new("reading-two-draws", "Reading.ReadingTests.first takes at most the count") { Project = Project },
            new("reading-bool", "Reading.ReadingTests.reversing twice is the list") { Project = Project },
            new("formats-non-canonical", "Formats.FormatsTests.only one text decodes to these bytes") { Project = Project },
            new("formats-paths-checkout", "Formats.FormatsTests.a checkout never writes into .git") { Project = Project });
    }

    [Fact]
    public void The_failures_are_the_bank_account_pages() =>
        Failing.Capture(
            "fsharp/bank-account",
            new Failing("step-2", "Banking.BankAccountTests.a transfer with a fee keeps the total", "0x4f1c2a9e7b3d5f60") { Project = Project });

    [Fact]
    public void The_failures_are_the_reading_pages() =>
        Failing.Capture(
            "fsharp/reading",
            new("a-basket", "Reading.ReadingTests.a basket costs under a thousand") { Project = Project },
            new("a-pin-that-fails", "Reading.ReadingTests.sort by set keeps size") { Project = Project });

    [Fact]
    public void The_failures_are_the_following_pages() =>
        Failing.Capture(
            "fsharp/following",
            new("first", "Following.FollowingTests.the counter follows its model") { Project = Project },
            new("pinned", "Following.FollowingTests.the counter follows its model, pinned") { Project = Project });

    [Fact]
    public void The_passes_are_the_fsharp_pages() =>
        Passing.Capture(
            "fsharp-passes",
            Tried("calendar-ten-tries", "10"),
            Tried("calendar-a-hundred-tries", "100"));

    /// <summary>The F# calendar's run that follows its model, on <paramref name="tries"/> tries, in colour too.</summary>
    private static Failing Tried(string name, string tries) =>
        new(name, "HowSure.LeapYearTests.the calendar follows the model")
        {
            Project = Project,
            Under = new Dictionary<string, string> { ["PROPTASTIC_TRIES"] = tries },
            Coloured = true,
        };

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
            new("concurrency-check", "Concurrency.SharedAccountTests.withdrawals at once keep the books") { Project = Project, Coloured = true },
            new Failing("concurrency-pinned", "Concurrency.SharedAccountTests.withdrawals at once keep the books, pinned") { Project = Project }.Narrow(),
            new Failing("concurrency-follows", "Concurrency.SharedAccountTests.withdrawals at once follow a plain account") { Project = Project }.Narrow());

    [Fact]
    public void The_failures_are_the_concurrency_pages() =>
        Failing.Capture(
            "fsharp/concurrency",
            new("at-once", "Concurrency.SharedAccountTests.withdrawals at once keep the books") { Project = Project, Coloured = true },
            new Failing("pinned", "Concurrency.SharedAccountTests.withdrawals at once keep the books, pinned") { Project = Project }.Narrow(),
            new Failing("first", "Concurrency.SharedAccountTests.withdrawals from an empty account keep the books") { Project = Project }.Narrow(),
            new Failing("follows", "Concurrency.SharedAccountTests.withdrawals at once follow a plain account") { Project = Project }.Narrow());

    [Fact]
    public void The_passes_are_the_concurrency_pages() =>
        Passing.Capture(
            "fsharp/concurrency-passes",
            new Failing("fixed", "Concurrency.SharedAccountTests.the fix keeps the books") { Project = Project }.Narrow(),
            new Failing("follows", "Concurrency.SharedAccountTests.the fix follows a plain account") { Project = Project }.Narrow());
}
