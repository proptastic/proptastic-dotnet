// The cheatsheet's code: a property, the common domains, what a check can say, a stateful test and
// one on threads, each as short as a printed page allows.
using Proptastic;
using Proptastic.Docs.Support;
using Xunit;
using static Cheatsheet.BankingStep;
using static Proptastic.Properties;
using static Proptastic.Regions;

namespace Cheatsheet;

public record Trade(string Symbol, long Quantity);

public class CheatsheetTests
{
    /// <summary>The numbers, smallest first.</summary>
    static List<int> Sort(List<int> numbers) => [.. numbers.Order()];

    /// <summary>Sorts through a set, which keeps a repeated number once.</summary>
    static List<int> BySet(List<int> numbers) => [.. new SortedSet<int>(numbers)];

    // snippet: cheatsheet-property
    [Fact]
    public void SortKeepsSize()
    {
        ForAll(Lists(Integers())) // which inputs
            .Check(xs => Assert.Equal(xs.Count, Sort(xs).Count));
    }
    // end snippet

    [Fact]
    public void SortKeepsSizeTuned()
    {
        // snippet: cheatsheet-chain
        ForAll(Lists(Integers()))
            .Example([0, 0]) // runs first, every run
            .Tries(1_000) // random tries after the examples
            .Seed(0x5eed) // the same tries every run
            .Check(xs => Assert.Equal(xs.Count, Sort(xs).Count));
        // end snippet
    }

    [Fact]
    public void TwoDraws()
    {
        // snippet: cheatsheet-two-draws
        ForAll(Integers(), Integers()) // two draws, or more
            .Example(0, 1) // a value for each
            .Check((one, two) => Assert.Equal(one + two, two + one));
        // end snippet
    }

    [Fact]
    public void Domains()
    {
        // snippet: cheatsheet-domains
        var counts = Integers<long>().AtLeast(1).AtMost(1_000);
        var prices = Doubles().Finite().AtLeast(0);
        var codes = Strings().OfLength(3).From(Uppercase);
        var sides = Elements("buy", "sell");
        var baskets = Lists(counts).OfSize(AtLeast(1));
        var tags = Sets(codes);
        var stock = Maps(codes, counts);
        var notes = Optionals(Strings());
        var nonZero = Integers().Excluding(0);
        var evens = Integers().Map(half => half * 2);
        var small = Integers().Filter(number => number < 100);
        var mixed = OneOf(Weighted(3, evens), nonZero);
        var trades = Domain(codes, counts, (code, count) => new Trade(code, count));
        var typed = Any<Trade>().With(trade => trade.Quantity, counts);
        var lengths = Integers().AtLeast(0).AtMost(5);
        var sized = lengths.FlatMap(size => Lists(sides).OfSize(size));
        // end snippet
        ForAll(prices, baskets, tags, stock, notes, small)
            .Tries(10)
            .Check((price, basket, tag, held, note, under) => Assert.NotEmpty(basket));
        ForAll(nonZero, mixed, trades, typed, sized)
            .Tries(10)
            .Check((number, mix, trade, any, list) => Assert.NotEqual(0, number));
    }

    [Fact]
    public void Division()
    {
        // snippet: cheatsheet-inside
        var numbers = Integers().AtLeast(-1_000).AtMost(1_000);
        ForAll(numbers, numbers)
            .Check((num, den) =>
            {
                Assume(den != 0); // not a try: draw again
                Classify(num == 0, "zero"); // counted
                Require(10, num < 0, "negative"); // or fail
                Assert.Equal(num, num / den * den + num % den);
            });
        // end snippet
    }

    // snippet: cheatsheet-failing
    [Fact, FailsOnPurpose("cheatsheet")]
    public void BySetKeepsSize()
    {
        ForAll(Lists(Integers())) // sorts through a set
            .Check(xs => Assert.Equal(xs.Count, BySet(xs).Count));
    }
    // end snippet
}

public class MoreDomainsTests
{
    [Fact]
    public void TimesAndDates()
    {
        // snippet: cheatsheet-dates
        var days = Dates().AtLeast(new DateOnly(2026, 1, 1));
        var weekdays = Dates().Excluding(DayOfWeek.Saturday, DayOfWeek.Sunday);
        var noon = new TimeOnly(12, 0);
        var slots = Times().AtLeast(noon).Every(TimeSpan.FromMinutes(15));
        var moments = Instants();
        var waits = Durations().AtLeast(TimeSpan.Zero);
        var zoned = DateTimes().InZones(Zones());
        var cells = Dates().InSerials(Serial.Excel1900);
        // end snippet
        ForAll(days, weekdays, slots, moments, waits, zoned)
            .Tries(10)
            .Check((day, weekday, slot, moment, wait, at) => Assert.True(wait >= TimeSpan.Zero));
        ForAll(cells).Tries(10).Check(cell => Assert.False(double.IsNaN(cell)));
    }

    [Fact]
    public void NumbersAndFormats()
    {
        // snippet: cheatsheet-formats
        var prices = Decimals().Places(2).AtLeast(0m);
        var huge = BigIntegers();
        var ids = Uuids();
        var cards = LuhnNumbers();
        var accounts = Ibans();
        var typos = Isbns().Mistyped();
        var skus = Strings().Matching("[A-Z]{3}-[0-9]{4}");
        var payloads = Bytes().OfSize(AtMost(64));
        var encoded = Bytes().InBase64();
        // end snippet
        ForAll(prices, huge, ids, cards, accounts, typos)
            .Tries(10)
            .Check((price, big, id, card, account, typo) => Assert.True(price.Scale < 3));
        ForAll(skus, payloads, encoded)
            .Tries(10)
            .Check((sku, payload, text) => Assert.True(payload.Length <= 64));
    }
}

[FailsOnPurpose("cheatsheet")]
public class StepsTests
{
    static Domain<long> Amounts() => Integers<long>().AtLeast(1).AtMost(100);

    // snippet: cheatsheet-built-steps
    static BankingSteps<Bank> Built() =>
        BankingSteps.Steps(() => new Bank())
            .Open()
            .Deposit(Amounts())
            .Withdraw(Amounts())
            .Invariant("never below zero", bank => bank.NoneBelowZero());
    // end snippet

    // snippet: cheatsheet-built-check
    [Fact]
    public void TheBankKeepsItsBooks()
    {
        ForAll(Built()).Check();
    }
    // end snippet

    [Fact]
    public void TheBankKeepsItsBooksPinned()
    {
        // snippet: cheatsheet-built-pinned
        ForAll(Built())
            .Example(Open(), Withdraw(Account(1), 1L)) // pasted
            .Check();
        // end snippet
    }

    // snippet: cheatsheet-threads
    static Steps<Counter> ACounter() =>
        Steps(() => new Counter(Lock("counter")))
            .Step("next", counter => Record(counter.Next()));
    // end snippet

    // snippet: cheatsheet-threads-check
    [Fact]
    public void EachNextIsNew()
    {
        ForAll(ACounter()).Threads(2).Check();
    }
    // end snippet
}

public class CheatsheetPageTests
{
    [Fact]
    public void The_failures_are_the_cheatsheets() =>
        Failing.Capture(
            "cheatsheet",
            new Failing("by-set", "Cheatsheet.CheatsheetTests.BySetKeepsSize"),
            new Failing("steps", "Cheatsheet.StepsTests.TheBankKeepsItsBooks"),
            new Failing("threads", "Cheatsheet.StepsTests.EachNextIsNew"));
}
