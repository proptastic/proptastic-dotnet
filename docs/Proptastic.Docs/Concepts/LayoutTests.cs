// The failure output page's layouts: a test shown by a display name, an order whose pin breaks
// across lines, and a name whose direction character is escaped.
using Proptastic;
using Proptastic.Docs.Support;
using Xunit;
using static Proptastic.Properties;

namespace Concepts;

[FailsOnPurpose("layout")]
public class LayoutTests
{
    private const string RightToLeft = "\u202e";

    [FailsOnPurpose("layout")]
    // snippet: a-test-shown-by-name
    public class WhenSorting
    {
        [Fact(DisplayName = "sorting keeps every element")]
        public void KeepsSizeNamed()
        {
            var numbers = Lists(Integers());
            ForAll(numbers)
                .Check(xs => Assert.Equal(xs.Count, xs.ToHashSet().Count));
        }
    }
    // end snippet

    // snippet: a-long-order
    static Domain<int> BigPrices() => Integers().AtLeast(50_000).AtMost(999_999);

    [Fact]
    public void ALongOrderStaysUnderAMillion()
    {
        ForAll(Lists(BigPrices()).OfSize(AtLeast(10)))
            .Check(prices => Assert.InRange(prices.Sum(), 0, 999_999));
    }
    // end snippet

    // snippet: a-name-shown-safely
    [Fact]
    public void ANameHasNoControlCharacters()
    {
        ForAll(Strings().From("ab" + RightToLeft))
            .Check(name =>
                Assert.DoesNotContain(RightToLeft, name, StringComparison.Ordinal));
    }
    // end snippet
}

public class LayoutPageTests
{
    [Fact]
    public void The_failures_are_the_layouts() =>
        Failing.Capture(
            "layout",
            new("shown-by-name", "Concepts.LayoutTests+WhenSorting.KeepsSizeNamed")
            {
                Shown = "sorting keeps every element",
            },
            new("a-long-order", "Concepts.LayoutTests.ALongOrderStaysUnderAMillion"),
            new("a-name", "Concepts.LayoutTests.ANameHasNoControlCharacters"));
}
