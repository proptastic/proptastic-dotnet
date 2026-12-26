// The property once the bill is fixed, its pin kept: it passes.
using Xunit;
using static Proptastic.Properties;

namespace Billing;

public class BillTests
{
    [Fact]
    public void SplittingABillKeepsEveryCent()
    {
        // snippet: bill-pinned
        ForAll(Integers<long>().AtLeast(0).AtMost(100_000),
                Integers().AtLeast(1).AtMost(12))
            .Example(/* totalInCents */ 1L, /* people */ 2)
            .Check((totalInCents, people) =>
            {
                var paid = Bill.Split(totalInCents, people).Sum();
                Assert.Equal(totalInCents, paid);
            });
        // end snippet
    }
}
