// The quickstart's test file, as a reader's project has it: a test of one example, and a property
// beside it that fails, as the page shows. Its snippets are the page's code; QuickstartTests writes
// them, as the page joins them, to docs/SortingFirst, where the failure is captured, so it names
// the lines a reader's file has. The failing test runs only where its capture is taken, so
// `dotnet test` here passes.
using Proptastic.Docs.Support;
// snippet: quickstart-test
using Xunit;
using static Proptastic.Properties;
using static Sorting.Sorter;

namespace Sorting.Tests;

// end snippet
// snippet: quickstart-property
public class SortTests
{
    [Fact]
    public void SortsThreeNumbers() => Assert.Equal([1, 2, 3], Sort([3, 1, 2]));

    // snippet: quickstart-keeps-size
    [Fact, FailsOnPurpose("quickstart")]
    public void SortKeepsSize()
    {
        var ints = Lists(Integers());
        ForAll(ints).Check(xs => Assert.Equal(xs.Count, Sort(xs).Count));
    }
    // end snippet
}
// end snippet
