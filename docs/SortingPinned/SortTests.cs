using Xunit;
using static Proptastic.Properties;
using static Sorting.Sorter;

namespace Sorting.Tests;

public class SortTests
{
    [Fact]
    public void SortsThreeNumbers() => Assert.Equal([1, 2, 3], Sort([3, 1, 2]));

    [Fact, FailsOnPurpose("quickstart")]
    public void SortKeepsSize()
    {
        var ints = Lists(Integers());
        ForAll(ints)
            .Example([0, 0]) // the input proptastic found
            .Check(xs => Assert.Equal(xs.Count, Sort(xs).Count));
    }
}
