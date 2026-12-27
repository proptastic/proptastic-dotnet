// The when-a-write-fails guide's failures, in C# and F#, each run alone and captured under
// `docs/output/failing/` and `docs/output/fsharp/failing/`.
using Proptastic.Docs.Support;
using Xunit;

namespace Proptastic.Docs.FailingWrites;

public class FailingPageTests
{
    [Fact]
    public void The_failures_are_the_failing_writes_pages() =>
        Failing.Capture(
            "failing",
            new("in-place", "FailingWrites.WatchlistTests.AFailedSaveKeepsTheOldList"),
            new("charged-twice", "FailingWrites.PaymentsTests.AnOrderIsChargedOnce"));

    [Fact]
    public void The_failures_are_the_fsharp_failing_writes_pages() =>
        Failing.Capture(
            "fsharp/failing",
            new("in-place", "FailingWrites.WatchlistTests.a failed save keeps the old list") { Project = "Proptastic.Docs.FSharp" },
            new("charged-twice", "FailingWrites.PaymentsTests.an order is charged once") { Project = "Proptastic.Docs.FSharp" });
}
