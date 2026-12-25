// Reading a failure: a pinned example that fails, and a basket that's a class, not a record, so its
// pin is the seed.
using Proptastic.Docs.Support;
using Xunit;
using static Proptastic.Properties;

namespace Concepts;

// snippet: a-basket-class
/// <summary>A class, not a record: no C# source writes one.</summary>
public sealed class Basket(IEnumerable<int> prices)
{
    private readonly List<int> prices = [.. prices];

    public int Total => prices.Sum();

    public override string ToString() =>
        $"Basket [{string.Join(", ", prices)}]";
}
// end snippet

[FailsOnPurpose("reading")]
public class ReadingTests
{
    // snippet: a-basket-with-no-source
    [Fact]
    public void ABasketCostsUnderAThousand()
    {
        var baskets = Lists(Integers().AtLeast(1).AtMost(500))
            .Map(prices => new Basket(prices));
        ForAll(baskets).Check(basket => Assert.InRange(basket.Total, 0, 999));
    }
    // end snippet

    // snippet: a-pin-that-fails
    [Fact]
    public void SortBySetKeepsSize()
    {
        ForAll(Lists(Integers()))
            .Example([0, 0])
            .Check(xs => Assert.Equal(xs.Count, SortBySet(xs).Count));
    }
    // end snippet

    private static List<int> SortBySet(List<int> xs) => [.. xs.ToHashSet().Order()];
}

public class ReadingPageTests
{
    [Fact]
    public void The_failures_are_the_reading_pages() =>
        Failing.Capture(
            "reading",
            new("a-basket", "Concepts.ReadingTests.ABasketCostsUnderAThousand"),
            new("a-pin-that-fails", "Concepts.ReadingTests.SortBySetKeepsSize"));
}
