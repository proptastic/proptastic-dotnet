// The domains guide's properties, and the failures it shows.
using Proptastic;
using Proptastic.Docs.Support;
using Xunit;
using static Desk.Drawn;
using static Proptastic.Properties;

namespace Desk;

public class DomainsTests
{
    // snippet: two-lots
    [Fact]
    public void AQuantitySplitsIntoTwoLots()
    {
        ForAll(Quantities()).Check(quantity =>
        {
            int firstLot = quantity / 2;
            int secondLot = quantity - firstLot;

            Assert.Equal(quantity, firstLot + secondLot);
        });
    }
    // end snippet

    // snippet: names-are-never-blank
    [Fact]
    public void AnAccountNameTrimsToSomething()
    {
        ForAll(AccountNames()).Check(name => Assert.NotEmpty(name.Trim()));
    }
    // end snippet

    // snippet: round-lot-property
    [Fact]
    public void ARoundLotIsAWholeNumberOfHundreds()
    {
        ForAll(RoundLots()).Check(quantity => Assert.Equal(0, quantity % 100));
    }
    // end snippet

    // snippet: health-allowed
    [Fact]
    public void ARoundLotByFilterIsAWholeNumberOfHundreds()
    {
        ForAll(RoundLotsByFilter())
            .Allow("filter", "this page shows the filter's cost")
            .Check(lot => Assert.Equal(0, lot % 100));
    }
    // end snippet

    // snippet: excluding-zero
    static Domain<int> Divisors() =>
        Integers().AtLeast(-1_000).AtMost(1_000).Excluding(0);

    [Fact]
    public void DividingThenMultiplyingGivesTheNumberBack()
    {
        // int.MinValue / -1 overflows: leave it out
        ForAll(Integers().GreaterThan(int.MinValue), Divisors())
            .Check((number, divisor) =>
            {
                var back = number / divisor * divisor + number % divisor;
                Assert.Equal(number, back);
            });
    }
    // end snippet

    // snippet: assume-a-range
    [Fact]
    public void ClampingKeepsAValueInItsRange()
    {
        ForAll(Integers(), Integers(), Integers())
            .Check((value, low, high) =>
            {
                Assume(low <= high);
                int clamped = Clamp(value, low, high);
                Assert.InRange(clamped, low, high);
            });
    }
    // end snippet

    // snippet: assume-xunit
    [Fact]
    public void ClampingKeepsAValueInItsRangeWithXunit()
    {
        ForAll(Integers(), Integers(), Integers())
            .Check((value, low, high) =>
            {
                Assert.SkipUnless(low <= high, "an empty range");
                int clamped = Clamp(value, low, high);
                Assert.InRange(clamped, low, high);
            });
    }
    // end snippet

    // snippet: order-property
    [Fact]
    public void AnOrderNamesItsSymbol()
    {
        ForAll(Orders()).Check(order =>
        {
            var description = order.Describe();
            Assert.Contains(order.Symbol, description, StringComparison.Ordinal);
        });
    }
    // end snippet

    // snippet: any-order
    [Fact]
    public void AnyOrderNamesItsSymbol()
    {
        ForAll(Any<Order>()).Check(order =>
        {
            var description = order.Describe();
            Assert.Contains(order.Symbol, description, StringComparison.Ordinal);
        });
    }
    // end snippet

    [Fact]
    public void Every_domain_on_the_page_draws_what_it_says()
    {
        ForAll(Notes(), Tickers(), OrderIds(), Baskets(), Watchlists(), Holdings())
            .Check((note, ticker, id, basket, watchlist, holding) =>
            {
                Assert.InRange(note.EnumerateRunes().Count(), 0, 20);
                Assert.InRange(ticker.Length, 1, 5);
                Assert.Equal(12, id.Length);
                Assert.InRange(basket.Count, 1, 5);
                Assert.Subset(new HashSet<string> { "AAPL", "MSFT", "NVDA" }, watchlist);
                Assert.All(holding.Values, quantity => Assert.True(quantity > 0));
            });
        ForAll(Trades(), TradesByName(), AnyTrades())
            .Check((byPosition, byName, byType) =>
                Assert.All([byPosition, byName, byType], trade => Assert.InRange(trade.Quantity, 1, 10_000)));
    }
}

[FailsOnPurpose("domains")]
public class TradeTests
{
    // snippet: trade-value
    [Fact]
    public void ATradesValueIsItsQuantityTimesItsPrice()
    {
        ForAll(Trades()).Check(trade =>
        {
            long expected = (long)trade.Quantity * trade.PriceInCents;

            Assert.Equal(expected, trade.ValueInCents);
        });
    }
    // end snippet

    // snippet: health-round-lots
    [Fact]
    public void ARoundLotIsAWholeNumberOfHundreds()
    {
        ForAll(RoundLotsByFilter()).Check(lot => Assert.Equal(0, lot % 100));
    }
    // end snippet

    // snippet: assume-too-much
    [Fact]
    public void ClampingIntoOneValueGivesThatValue()
    {
        ForAll(Integers(), Integers(), Integers())
            .Check((value, low, high) =>
            {
                Assume(low == high);
                Assert.Equal(low, Clamp(value, low, high));
            });
    }
    // end snippet
}

public class DomainsPageTests
{
    [Fact]
    public void The_failures_are_the_domains_pages() =>
        Failing.Capture(
            "domains",
            new Failing("trade-value", "Desk.TradeTests.ATradesValueIsItsQuantityTimesItsPrice"),
            new Failing("health-round-lots", "Desk.TradeTests.ARoundLotIsAWholeNumberOfHundreds"),
            new Failing("assume-too-much", "Desk.TradeTests.ClampingIntoOneValueGivesThatValue"),
            new Failing("health-large", "Health.HealthChecksTests.ADocumentSurvivesARoundTrip"));
}
