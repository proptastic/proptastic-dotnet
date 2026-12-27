// The quickstart page: the property it has you write, failing as it shows, and failing again on
// the example it has you pin, and as a coding agent reads it. Each runs from the file as the page
// has you type it, so the line a failure names is the line in a reader's file.
using Proptastic.Docs.Support;
using Xunit;

namespace Proptastic.Docs.Quickstart;

public class QuickstartTests
{
    [Fact]
    public void The_failures_are_the_quickstarts()
    {
        var first = Typed.Joined("quickstart-test", "quickstart-property");
        Typed.Hold("SortingFirst", "SortTests.cs", first);
        Typed.Hold("SortingPinned", "SortTests.cs", Typed.Replaced(first, "quickstart-keeps-size", "quickstart-pinned", "    "));
        Failing.Capture(
            "quickstart",
            new("first", "Sorting.Tests.SortTests.SortKeepsSize") { Project = "SortingFirst", Coloured = true },
            new("pinned", "Sorting.Tests.SortTests.SortKeepsSize") { Project = "SortingPinned" },
            new("agent", "Sorting.Tests.SortTests.SortKeepsSize")
            {
                Project = "SortingFirst",
                Under = new Dictionary<string, string> { ["PROPTASTIC_AGENT"] = "1" },
            });
    }
}
