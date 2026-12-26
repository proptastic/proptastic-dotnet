// The F# twins of the "How sure is a pass?" and "How values are drawn" pages' captures:
// Proptastic.Docs.FSharp's properties, each run alone and captured as the C#'s are, under
// `docs/output/fsharp/<page>/`.
using Proptastic.Docs.Support;
using Xunit;

namespace Proptastic.Docs.FSharp;

public class ConceptsBTests
{
    private const string Project = "Proptastic.Docs.FSharp";

    private const string Follows = "Concepts.HowSureTests.the calendar follows the model";

    private static Failing Tried(string name, string tries, string test = Follows) =>
        new(name, test, "0x5eed") { Project = Project, Under = new Dictionary<string, string> { ["PROPTASTIC_TRIES"] = tries } };

    [Fact]
    public void The_passes_are_the_how_sure_pages() =>
        Passing.Capture(
            "fsharp/calendar-passes",
            Tried("ten-tries", "10"),
            Tried("a-hundred-tries", "100"),
            Tried("a-thousand-tries", "1000"),
            Tried("a-thousand-tries-explained", "1000") with
            {
                Under = new Dictionary<string, string> { ["PROPTASTIC_TRIES"] = "1000", ["PROPTASTIC_EXPLAIN"] = "1" },
            },
            new Failing("this-century", "Concepts.HowSureTests.this century", "0x5eed") { Project = Project },
            new Failing("every-case-fixed", "Concepts.HowSureTests.every case, fixed", "0x5eed") { Project = Project },
            new Failing("every-year", "Concepts.HowSureTests.every year", "0x5eed") { Project = Project });

    [Fact]
    public void The_failures_are_the_how_sure_pages() =>
        Failing.Capture(
            "fsharp/calendar",
            Tried("ten-thousand-tries", "10000"),
            new Failing("this-century-by-rule", "Concepts.HowSureTests.this century by rule", "0x5eed") { Project = Project },
            new Failing("every-case", "Concepts.HowSureTests.every case", "0x5eed") { Project = Project });

    [Fact]
    public void The_failures_are_the_drawing_pages() =>
        Failing.Capture(
            "fsharp/drawing",
            new("sku", "Concepts.DrawingTests.a sku reads back as written") { Project = Project },
            new("half-the-baskets", "Concepts.DrawingTests.half the longer baskets hold twenty") { Project = Project });
}
