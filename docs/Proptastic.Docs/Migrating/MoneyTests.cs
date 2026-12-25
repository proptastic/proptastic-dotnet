// From example tests: a price format's example tests, the property that keeps them as examples
// and finds the amounts they missed, and one list of amounts both kinds of test read.
using System.Text.RegularExpressions;
using Patterns;
using Proptastic.Docs.Support;
using Xunit;
using static Proptastic.Properties;

namespace Migrating;

public class MoneyTests
{
    // snippet: money-examples
    [Theory]
    [InlineData(150, "1.50")]
    [InlineData(1099, "10.99")]
    [InlineData(99, "0.99")]
    public void FormatsAPrice(int cents, string shown)
    {
        Assert.Equal(shown, Money.Format(cents));
    }
    // end snippet

    // snippet: money-property
    [Fact, FailsOnPurpose("from-example-tests")]
    public void APriceReadsBackAsItsCents()
    {
        ForAll(Integers().AtLeast(0).AtMost(1_000_000))
            .Example(150)
            .Example(1_099)
            .Example(99)
            .Check(cents => Assert.Equal(cents, Money.Parse(Money.Format(cents))));
    }
    // end snippet
}

/// <summary>The fixed format the shared cases run against: the cents padded to two digits.</summary>
public static class PaddedMoney
{
    public static string Format(int cents) => $"{cents / 100}.{cents % 100:00}";

    public static int Parse(string text) => Money.Parse(text);
}

public partial class SharedExamplesTests
{
    // snippet: money-shared
    public static readonly int[] Amounts = [150, 1_099, 99];

    public static TheoryData<int> AmountRows => [.. Amounts];

    [Theory]
    [MemberData(nameof(AmountRows))]
    public void ShowsTwoDecimals(int cents)
    {
        Assert.Matches(TwoDecimals(), PaddedMoney.Format(cents));
    }

    [Fact]
    public void AnyAmountReadsBack()
    {
        ForAll(Integers().AtLeast(0).AtMost(1_000_000))
            .Examples(Amounts)
            .Check(cents =>
                Assert.Equal(cents, PaddedMoney.Parse(PaddedMoney.Format(cents))));
    }
    // end snippet

    [GeneratedRegex("^[0-9]+[.][0-9]{2}$")]
    private static partial Regex TwoDecimals();
}

public class FromExampleTestsPageTests
{
    [Fact]
    public void The_failure_is_the_from_example_tests_pages() =>
        Failing.Capture("from-example-tests", new Failing("money", "Migrating.MoneyTests.APriceReadsBackAsItsCents"));
}
