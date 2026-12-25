// Reading a failure: a basket that's a class, not a record, so its pin is the seed.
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
}

public class ReadingPageTests
{
    [Fact]
    public void The_failures_are_the_reading_pages() =>
        Failing.Capture("reading", new Failing("a-basket", "Concepts.ReadingTests.ABasketCostsUnderAThousand"));
}
