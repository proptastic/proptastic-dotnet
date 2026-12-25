// "A type from another library": NodaTime's dates and NodaMoney's amounts, drawn as proptastic's
// own values and mapped to theirs, each domain saying how its values are written.
using NodaMoney;
using NodaTime;
using Proptastic;
using Proptastic.Docs.Support;
using Xunit;
using static Proptastic.Properties;

namespace AnotherLibrary;

public static class Foreign
{
    // snippet: foreign-dates
    public static Domain<LocalDate> Weekdays() =>
        Dates()
            .AtLeast(new DateOnly(2026, 1, 1))
            .AtMost(new DateOnly(2026, 12, 31))
            .Excluding(DayOfWeek.Saturday, DayOfWeek.Sunday)
            .Map(LocalDate.FromDateOnly)
            .WrittenAs(day =>
                $"new LocalDate({day.Year}, {day.Month}, {day.Day})");
    // end snippet

    // snippet: foreign-money
    static readonly Currency[] Currencies =
        [.. new[] { "USD", "JPY", "GBP", "BHD", "KWD" }.Select(Currency.FromCode)];

    /// <summary>
    /// An amount drawn as minor units: always valid for its currency.
    /// </summary>
    public static Domain<Money> Amounts() =>
        Domain(Elements(Currencies), MinorUnits(1_000_000_000),
            Money (currency, minor) => Money.FromMinorUnits(minor, currency))
            .WrittenAs(amount =>
                $"Money.FromMinorUnits({amount.ToMinorUnits()}, "
                + $"Currency.FromCode(\"{amount.Currency.Code}\"))");

    public static Domain<long> MinorUnits(long most) =>
        Integers<long>().AtLeast(-most).AtMost(most);
    // end snippet
}

public class AnotherLibraryTests
{
    // snippet: foreign-money-properties
    [Fact]
    public void AddingThenTakingAwayGivesTheAmountBack()
    {
        ForAll(Foreign.Amounts(), Foreign.MinorUnits(1_000_000))
            .Check((amount, minor) =>
            {
                var other = Money.FromMinorUnits(minor, amount.Currency);

                Assert.Equal(amount, amount + other - other);
            });
    }

    [Fact]
    public void ASplitSumsBackToTheWhole()
    {
        ForAll(Foreign.Amounts(), Integers().AtLeast(1).AtMost(12))
            .Check((amount, parts) =>
            {
                var minor = amount.ToMinorUnits();
                var share = Money.FromMinorUnits(minor / parts, amount.Currency);
                var others = share * (parts - 1);
                var last = amount - others;

                Assert.Equal(amount, others + last);
                var over = Math.Abs((last - share).ToMinorUnits());
                Assert.True(over < parts);
            });
    }
    // end snippet
}

[FailsOnPurpose("another-library")]
public class AnotherLibraryFailingTests
{
    // snippet: foreign-settles-on-a-weekday
    [Fact]
    public void ATradeSettlesOnAWeekday()
    {
        ForAll(Foreign.Weekdays()).Check(trade =>
        {
            var settled = Settlement.Settle(trade).DayOfWeek;
            Assert.True(settled <= IsoDayOfWeek.Friday, $"settles on {settled}");
        });
    }
    // end snippet

    // snippet: foreign-money-fee
    [Fact]
    public void AFeeIsNeverZero()
    {
        var amounts = Foreign.Amounts().Filter(amount => amount.Amount != 0);
        ForAll(amounts).Check(amount =>
        {
            var fee = amount * 0.01m;
            Assert.True(fee.Amount != 0m, "the fee rounds to nothing");
        });
    }
    // end snippet
}

public class AnotherLibraryPageTests
{
    [Fact]
    public void A_fee_is_zero_up_to_half_a_dollar()
    {
        var usd = Currency.FromCode("USD");
        Assert.Equal(0m, (new Money(0.50m, usd) * 0.01m).Amount);
        Assert.NotEqual(0m, (new Money(0.51m, usd) * 0.01m).Amount);
    }

    [Fact]
    public void The_failures_are_the_pages() =>
        Failing.Capture(
            "another-library",
            new Failing("settles", "AnotherLibrary.AnotherLibraryFailingTests.ATradeSettlesOnAWeekday"),
            new Failing("fee", "AnotherLibrary.AnotherLibraryFailingTests.AFeeIsNeverZero"));
}
