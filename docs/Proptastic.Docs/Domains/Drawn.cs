// The domains guide's domains: numbers, strings, collections, map and filter, records and
// their kinds.
using Proptastic;
using static Proptastic.Properties;

namespace Desk;

public static class Drawn
{
    // snippet: quantities-and-prices
    public static Domain<int> Quantities() =>
        Integers().AtLeast(1).AtMost(10_000);

    public static Domain<int> PricesInCents() =>
        Integers().GreaterThan(0).LessThan(1_000_000);
    // end snippet

    // snippet: symbols-and-sides
    public static Domain<string> Symbols() =>
        Elements("AAPL", "MSFT", "NVDA");

    public static Domain<Side> Sides() =>
        Any<Side>();
    // end snippet

    // snippet: notes
    public static Domain<string> Notes() =>
        Strings().OfLength(AtMost(20));
    // end snippet

    // snippet: alphabets
    public static Domain<string> Tickers() =>
        Strings().From(Uppercase).OfLength(AtLeast(1), AtMost(5));

    public static Domain<string> OrderIds() =>
        Strings().From(Uppercase, Digits).OfLength(12);
    // end snippet

    // snippet: non-blank
    public static Domain<string> AccountNames() =>
        Strings().NonBlank().SingleLine().OfLength(AtMost(40));
    // end snippet

    // snippet: collections
    public static Domain<List<string>> Baskets() =>
        Lists(Symbols()).OfSize(AtLeast(1), AtMost(5));

    public static Domain<HashSet<string>> Watchlists() =>
        Sets(Symbols());

    public static Domain<Dictionary<string, int>> Holdings() =>
        Maps(Symbols(), Quantities());
    // end snippet

    // snippet: round-lots
    public static Domain<int> RoundLots() =>
        Integers().AtLeast(1).AtMost(100).Map(lots => lots * 100);

    public static Domain<int> RoundLotsByFilter() =>
        Quantities().Filter(quantity => quantity % 100 == 0);
    // end snippet

    // snippet: trades
    public static Domain<Trade> Trades() =>
        Domain(Symbols(), Sides(), Quantities(), PricesInCents(),
            (symbol, side, quantity, price) =>
                new Trade(symbol, side, quantity, price));
    // end snippet

    // snippet: trades-by-name
    public static Domain<Trade> TradesByName() =>
        Domain(source => new Trade(
            Symbol: source.Draw(Symbols()),
            Side: source.Draw(Sides()),
            Quantity: source.Draw(Quantities()),
            PriceInCents: source.Draw(PricesInCents())));
    // end snippet

    // snippet: any-trades
    public static Domain<Trade> AnyTrades() =>
        Any<Trade>()
            .With(trade => trade.Symbol, Symbols())
            .With(trade => trade.Quantity, Quantities())
            .With(trade => trade.PriceInCents, PricesInCents());
    // end snippet

    // snippet: orders
    public static Domain<Order> Orders() =>
        OneOf(MarketOrders(), LimitOrders());

    public static Domain<Order> MarketOrders() =>
        Domain(Symbols(), Quantities(),
            Order (symbol, quantity) => new MarketOrder(symbol, quantity));

    public static Domain<Order> LimitOrders() =>
        Domain(Symbols(), Quantities(), PricesInCents(),
            Order (symbol, quantity, limit) =>
                new LimitOrder(symbol, quantity, limit));
    // end snippet

    /// <summary><paramref name="value"/> brought into <paramref name="low"/> to <paramref name="high"/>.</summary>
    public static int Clamp(int value, int low, int high) =>
        Math.Min(Math.Max(value, low), high);
}
