// The inherited desk's own tests: each passes.
using Xunit;

namespace Inherited;

public class TradingDeskTests
{
    // snippet: inherited-tests
    [Fact]
    public void AnOrderThatFitsIsExecuted()
    {
        var desk = new TradingDesk(80, 15, 100);
        desk.Check("A");
        desk.Execute("A");
        Assert.Equal(95, desk.Position);
        Assert.Equal(["A"], desk.Fills());
    }

    [Fact]
    public void AnOrderPastTheLimitIsRejected()
    {
        var desk = new TradingDesk(90, 15, 100);
        desk.Check("A");
        Assert.Equal(DeskStatus.Rejected, desk.Status("A"));
    }

    [Fact]
    public void TheSecondOrderSeesTheFirst()
    {
        var desk = new TradingDesk(80, 15, 100);
        desk.Check("A");
        desk.Execute("A");
        desk.Check("B");
        Assert.Equal(DeskStatus.Rejected, desk.Status("B"));
    }
    // end snippet
}
