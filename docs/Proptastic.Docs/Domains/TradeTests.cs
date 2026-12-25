// The domains page's trades: a record drawn property by property, whose value overflows.
using Proptastic;
using Proptastic.Docs.Support;
using Xunit;
using static Proptastic.Properties;

namespace Domains;

// snippet: trade-record
public enum Side { Buy, Sell }

public record Trade(string Symbol, Side Side, int Quantity, int PriceInCents)
{
    /// <summary>The quantity times the price, wrapping past its ends.</summary>
    public int ValueInCents => unchecked(Quantity * PriceInCents);
}
// end snippet

[FailsOnPurpose("domains")]
public class TradeTests
{
    // snippet: trades
    static Any<Trade> Trades() =>
        Any<Trade>()
            .With(trade => trade.Symbol, Elements("AAPL", "MSFT", "NVDA"))
            .With(trade => trade.Quantity, Integers().AtLeast(1).AtMost(10_000))
            .With(trade => trade.PriceInCents, PricesInCents());

    static Domain<int> PricesInCents() =>
        Integers().GreaterThan(0).LessThan(1_000_000);
    // end snippet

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
}

public class DomainsPageTests
{
    [Fact]
    public void The_failures_are_the_domains_pages() =>
        Failing.Capture("domains", new Failing("trade-value", "Domains.TradeTests.ATradesValueIsItsQuantityTimesItsPrice"));
}
