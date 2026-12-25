// The quickstart's test file after its step 4, as a reader's project has it: SortTests, with the
// counterexample its property found pinned, so it fails on that before drawing anything.
using Proptastic.Docs.Support;
using Xunit;
using static Proptastic.Properties;
using static Sorting.Sorter;

namespace Sorting.Tests;

[FailsOnPurpose("quickstart")]
public class SortTests
{
    [Fact]
    public void SortsThreeNumbers() => Assert.Equal([1, 2, 3], Sort([3, 1, 2]));

    // snippet: quickstart-pinned
    [Fact]
    public void SortKeepsSize()
    {
        var ints = Lists(Integers());
        ForAll(ints)
            .Example([0, 0]) // the input proptastic found
            .Check(xs => Assert.Equal(xs.Count, Sort(xs).Count));
    }
    // end snippet
}
