// Every value: a small domain run once each, a fee waived where it shouldn't be, the hint a pass
// gives where every value would fit, and draws too many to run them all.
using Proptastic.Docs.Support;
using Xunit;
using static Proptastic.Properties;

namespace Concepts;

public class EveryValueTests
{
    public enum Side { Buy, Sell }

    /// <summary>The fee in cents: 1 per lot, waived for an urgent buy of up to 2 lots.</summary>
    static int Fee(Side side, int lots, bool urgent) =>
        side == Side.Buy && urgent && lots < 2 ? 0 : lots;

    // snippet: exhaustively-fee
    [Fact]
    public void AFeeIsNeverMoreThanALotEach()
    {
        ForAll(Any<Side>(), Integers().AtLeast(1).AtMost(10), Booleans())
            .Exhaustively()
            .Check((side, lots, rush) =>
                Assert.True(Fee(side, lots, rush) <= lots));
    }
    // end snippet

    // snippet: exhaustively-waived
    [Fact, FailsOnPurpose("every-value")]
    public void AnUrgentBuyOfUpToTwoLotsIsFree()
    {
        ForAll(Integers().AtLeast(1).AtMost(10))
            .Exhaustively()
            .Check(lots => Assert.True(lots > 2 || Fee(Side.Buy, lots, true) == 0));
    }
    // end snippet

    // snippet: exhaustively-hint
    [Fact]
    public void AFeeIsNeverMoreThanALot()
    {
        ForAll(Integers().AtLeast(1).AtMost(10), Booleans())
            .Check((lots, rush) => Assert.True(Fee(Side.Sell, lots, rush) <= lots));
    }
    // end snippet

    // snippet: exhaustively-too-many
    [Fact, FailsOnPurpose("every-value")]
    public void AFeeIsNeverMoreThanALotForAnyCount()
    {
        ForAll(Integers().AtLeast(1), Booleans())
            .Exhaustively()
            .Check((lots, rush) => Assert.True(Fee(Side.Sell, lots, rush) <= lots));
    }
    // end snippet
}

public class EveryValuePageTests
{
    private const string Test = "Concepts.EveryValueTests.";

    [Fact]
    public void The_failures_are_the_every_value_pages() =>
        Failing.Capture(
            "every-value",
            new Failing("waived", Test + "AnUrgentBuyOfUpToTwoLotsIsFree"),
            new Failing("too-many", Test + "AFeeIsNeverMoreThanALotForAnyCount"));

    [Fact]
    public void The_passes_are_the_every_value_pages() =>
        Passing.Capture(
            "every-value-passes",
            new Failing("fee", Test + "AFeeIsNeverMoreThanALotEach"),
            new Failing("hint", Test + "AFeeIsNeverMoreThanALot"));
}
