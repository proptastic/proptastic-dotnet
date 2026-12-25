// The properties page's property: sorting keeps a list's size, with the input a failure found pinned.
using Xunit;
using static Proptastic.Properties;

namespace Concepts;

public class OverviewTests
{
    // snippet: sort-keeps-size
    [Fact]
    public void SortKeepsSize()
    {
        ForAll(Lists(Integers()))
            .Example([0, 0])
            .Check(xs => Assert.Equal(xs.Count, Sort(xs).Count));
    }
    // end snippet

    private static List<int> Sort(List<int> xs) => [.. xs.Order()];
}
