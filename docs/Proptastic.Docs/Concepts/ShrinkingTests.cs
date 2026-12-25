// The shrinking page: a basket whose failure shrinks to its boundary, a name that shrinks to plain
// letters, and a cache kept between tries, whose failure doesn't come back.
using Proptastic.Docs.Support;
using Xunit;
using static Proptastic.Properties;

namespace Concepts;

[FailsOnPurpose("shrinking")]
public class ShrinkingTests
{
    // snippet: a-small-basket
    [Fact]
    public void ASmallBasketCostsUnderAHundred()
    {
        var baskets = Lists(Integers().AtLeast(0).AtMost(1_000)).OfSize(AtMost(5));
        ForAll(baskets).Check(prices => Assert.InRange(Total(prices), 0, 99));
    }
    // end snippet

    // snippet: a-short-name
    [Fact]
    public void ANameFitsTheField()
    {
        ForAll(Strings()).Check(name => Assert.InRange(name.Length, 0, 5));
    }
    // end snippet

    // snippet: a-cache-property
    [Fact]
    public void TheCacheAnswersTheListPrice()
    {
        var cache = new PriceCache(); // one cache for every try, kept between them
        ForAll(Integers().AtLeast(1).AtMost(1_000))
            .Check(sku => Assert.Equal(ListPrice(sku), cache.Price(sku)));
    }
    // end snippet

    private static int Total(List<int> prices) => prices.Sum();

    private static int ListPrice(int sku) => sku + 100;

    /// <summary>A cache that answers 0 the first time it's asked for a price.</summary>
    private sealed class PriceCache
    {
        private readonly HashSet<int> asked = [];

        public int Price(int sku) => asked.Add(sku) ? 0 : ListPrice(sku);
    }
}

public class ShrinkingPageTests
{
    [Fact]
    public void The_failures_are_the_shrinking_pages() =>
        Failing.Capture(
            "shrinking",
            new("as-found", "Concepts.ShrinkingTests.ASmallBasketCostsUnderAHundred")
            {
                Under = new Dictionary<string, string> { ["PROPTASTIC_SHRINK"] = "false" },
            },
            new("shrunk", "Concepts.ShrinkingTests.ASmallBasketCostsUnderAHundred"),
            new("a-short-name", "Concepts.ShrinkingTests.ANameFitsTheField"),
            new("flaky", "Concepts.ShrinkingTests.TheCacheAnswersTheListPrice"));
}
