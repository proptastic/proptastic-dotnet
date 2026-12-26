// The bill-splitting story proptastic.io tells: the example test that passes, and the property
// that doesn't. The class runs only where its failure is captured (BillPageTests).
using Proptastic.Docs.Support;
using Xunit;
using static Proptastic.Properties;

namespace Billing;

[FailsOnPurpose("bill")]
public class BillTests
{
    // snippet: bill-example
    [Fact]
    public void ABillOf1000SplitsBetweenFour()
    {
        var shares = Bill.Split(1000, 4);
        Assert.Equal([250, 250, 250, 250], shares);
    }
    // end snippet

    // snippet: bill-property
    [Fact]
    public void SplittingABillKeepsEveryCent()
    {
        // which inputs: any bill, between any 1 to 12 people
        ForAll(Integers<long>().AtLeast(0).AtMost(100_000),
                Integers().AtLeast(1).AtMost(12))
            .Check((totalInCents, people) =>
            {
                // split it, then add up what everyone paid
                var paid = Bill.Split(totalInCents, people).Sum();
                // the rule: together they paid the whole bill
                Assert.Equal(totalInCents, paid);
            });
    }
    // end snippet
}

public class BillPageTests
{
    [Fact]
    public void The_failure_is_the_bills() =>
        Failing.Capture(
            "bill",
            new Failing("failure", "Billing.BillTests.SplittingABillKeepsEveryCent", "0x3a9b3a170143cbac") { Coloured = true });
}
