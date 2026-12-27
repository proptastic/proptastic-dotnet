// The quickstart's property after its step 4, with the counterexample it found pinned, so it fails
// on that before drawing anything. The page shows it in SortKeepsSize's place; QuickstartTests
// writes the file that makes, line for line, to docs/SortingPinned, where its failure is captured.
using Proptastic.Docs.Support;
using Xunit;
using static Proptastic.Properties;
using static Sorting.Sorter;

namespace Sorting.Tests.Pinned;

public class SortTests
{
    // snippet: quickstart-pinned
    [Fact, FailsOnPurpose("quickstart")]
    public void SortKeepsSize()
    {
        var ints = Lists(Integers());
        ForAll(ints)
            .Example([0, 0]) // the input proptastic found
            .Check(xs => Assert.Equal(xs.Count, Sort(xs).Count));
    }
    // end snippet
}
