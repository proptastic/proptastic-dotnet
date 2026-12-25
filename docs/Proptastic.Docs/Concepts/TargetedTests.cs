// Targeted tries: a score each try gives, which the run climbs toward the baskets that cost the
// most, where the one bug is.
using Proptastic.Docs.Support;
using Xunit;
using static Proptastic.Properties;

namespace Concepts;

public class TargetedTests
{
    static long Total(List<int> basket) => basket.Sum(price => (long)price);

    /// <summary>Free delivery is a promise for baskets under 15,000 cents, said to hold for every basket.</summary>
    static bool DeliveredFree(List<int> basket) => Total(basket) < 15_000;

    // snippet: target-totals
    [Fact, FailsOnPurpose("targeted")]
    public void DeliveryIsFreeForEveryBasket()
    {
        ForAll(Lists(Integers().AtLeast(0).AtMost(1_000)))
            .Check(basket =>
            {
                Target(Total(basket));
                Classify(Total(basket) >= 10_000, "10,000 cents or more");
                Assert.True(DeliveredFree(basket));
            });
    }
    // end snippet
}

public class TargetedPageTests
{
    [Fact]
    public void The_failure_is_the_targeted_tries_pages() =>
        Failing.Capture("targeted", new Failing("totals", "Concepts.TargetedTests.DeliveryIsFreeForEveryBasket", "0xf"));
}
