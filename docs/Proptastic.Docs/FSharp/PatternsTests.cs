// The pattern pages' F#: Proptastic.Docs.FSharp's properties that fail on purpose, each run alone
// and captured as the C#'s are, under `docs/output/fsharp/patterns/`.
using Proptastic.Docs.Support;
using Xunit;

namespace Proptastic.Docs.FSharp;

public class PatternsTests
{
    private const string Project = "Proptastic.Docs.FSharp";

    private const string Module = "Patterns.PatternsTests.";

    [Fact]
    public void The_failures_are_the_pattern_pages() =>
        Failing.Capture(
            "fsharp/patterns",
            Failed("commutativity", "combining baskets in either order agrees"),
            Failed("conservation", "splitting a bill keeps every cent"),
            Failed("idempotence", "tidying twice is tidying once"),
            Failed("invariant", "a playlist never holds more than five songs"),
            // F#'s draws are keyed on the test's own name, so 0x5eed draws other values than C#'s:
            // these three start from a seed whose run fails as the C#'s does, with its counterexample.
            Failed("order-laws", "by priority is an order") with { Seed = "0xb" },
            Failed("equality-laws", "identifiers are equal as they hash") with { Seed = "0x1" },
            Failed("metamorphic", "a heavier parcel never costs less") with { Seed = "0x1" },
            Failed("reference", "binary search agrees with a scan"),
            Failed("round-trip", "parsing undoes formatting"),
            Failed("time-round-trip", "a time reads back as it was written"),
            Failed("date-round-trip", "a date reads back as it was written"));

    private static Failing Failed(string name, string test) => new(name, Module + test) { Project = Project };
}
