// The quickstart page: the property it has you write, failing as it shows, and failing again on
// the example it has you pin.
using Proptastic.Docs.Support;
using Xunit;

namespace Proptastic.Docs.Quickstart;

public class QuickstartTests
{
    [Fact]
    public void The_failures_are_the_quickstarts() =>
        Failing.Capture(
            "quickstart",
            new("first", "Sorting.Tests.SortTests.SortKeepsSize"),
            new("pinned", "Sorting.Tests.SortPinnedTests.SortKeepsSize"));
}
