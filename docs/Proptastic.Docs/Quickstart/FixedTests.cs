// Step 5: the sort fixed, so the test and the property with its example both pass, as the page
// says. The fixed library has the same namespace and class as the one the page starts from, so it's
// reached by its alias.
extern alias Fixed;

using Xunit;
using static Fixed::Sorting.Sorter;
using static Proptastic.Properties;

namespace Proptastic.Docs.Quickstart;

public class FixedTests
{
    [Fact]
    public void SortsThreeNumbers() => Assert.Equal([1, 2, 3], Sort([3, 1, 2]));

    [Fact]
    public void SortKeepsSize()
    {
        var ints = Lists(Integers());
        ForAll(ints)
            .Example([0, 0])
            .Check(xs => Assert.Equal(xs.Count, Sort(xs).Count));
    }
}
