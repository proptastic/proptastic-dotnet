// The quickstart's test file, as a reader's project has it: a test of one example, and a property
// beside it that fails, as the page shows. The failing class runs only where its capture is taken
// (QuickstartTests), so `dotnet test` here passes.
using Proptastic.Docs.Support;
// snippet: quickstart-test
using Xunit;
using static Proptastic.Properties;
using static Sorting.Sorter;

namespace Sorting.Tests;

// end snippet
[FailsOnPurpose("quickstart")]
// snippet: quickstart-property
public class SortTests
{
    [Fact]
    public void SortsThreeNumbers() => Assert.Equal([1, 2, 3], Sort([3, 1, 2]));

    [Fact]
    public void SortKeepsSize()
    {
        var ints = Lists(Integers());
        ForAll(ints).Check(xs => Assert.Equal(xs.Count, Sort(xs).Count));
    }
}
// end snippet

/// <summary>Step 4: the counterexample pinned, so the property fails on it before drawing anything.</summary>
[FailsOnPurpose("quickstart")]
public class SortPinnedTests
{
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
