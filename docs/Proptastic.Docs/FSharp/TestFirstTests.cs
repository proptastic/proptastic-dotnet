// The F# twins of the test-first guides' failures and the from-example-tests page's: each run alone
// and captured as the C#'s are, under `docs/output/fsharp/<page>/`.
using Proptastic.Docs.Support;
using Xunit;

namespace Proptastic.Docs.FSharp;

public class TestFirstTests
{
    private const string Project = "Proptastic.Docs.FSharp";

    /// <summary>The setting a coding agent runs the tests under.</summary>
    private static readonly Dictionary<string, string> Agent = new() { ["PROPTASTIC_AGENT"] = "1" };

    /// <summary>
    /// A seed whose first try at the stub is bigger than the smallest failure, so it shrinks, and
    /// the failure says which values didn't matter, as the page says it does and the C#'s does. At
    /// <c>0x5eed</c> the F# test's name draws 1 item, 1 to a page, first: nothing to shrink, and no
    /// <c>fails for any</c>, as an input shrinking left alone isn't explained.
    /// </summary>
    private const string Shrinks = "0x1";

    [Fact]
    public void The_failures_are_the_test_first_pages() =>
        Failing.Capture(
            "fsharp/test-first",
            new Failing("stub", "TestFirst.Stub.PagesTests.every item has a place", Shrinks) { Project = Project },
            new Failing("agent", "TestFirst.Stub.PagesTests.every item has a place", Shrinks) { Project = Project, Under = Agent },
            new Failing("pinned", "TestFirst.Pinned.PagesTests.every item has a place") { Project = Project },
            new Failing("constant", "TestFirst.Constant.PagesTests.every item has a place") { Project = Project },
            new Failing("last-page", "TestFirst.OneEach.LastPageTests.the last page is never empty") { Project = Project },
            new Failing("round-down", "TestFirst.RoundDown.PagesTests.every item has a place") { Project = Project },
            new Failing("round-up", "TestFirst.RoundUp.PagesTests.every item has a place") { Project = Project },
            new Failing("refactor", "TestFirst.Refactor.PagesTests.the last page is never empty") { Project = Project },
            new Failing("agrees", "TestFirst.Refactor.ReferenceTests.agrees with the code it replaces") { Project = Project });

    [Fact]
    public void The_failure_is_the_from_example_tests_pages() =>
        Failing.Capture(
            "fsharp/from-example-tests",
            new Failing("money", "Migrating.MoneyTests.a price reads back as its cents") { Project = Project });
}
