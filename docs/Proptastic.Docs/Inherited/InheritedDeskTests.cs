// "From code to design": the inherited desk follows the spec backed out of it, and doesn't follow
// the design meant for it.
using Proptastic;
using Proptastic.Docs.Support;
using Xunit;
using static Proptastic.Properties;

namespace Inherited;

public static class InheritedSteps
{
    static readonly string[] Orders = ["A", "B", "C"];

    /// <summary>
    /// Each order's status, as the spec spells it: <c>A :> "approved"</c>.
    /// </summary>
    public static Dictionary<string, string> Statuses(TradingDesk desk) =>
        Orders.ToDictionary(order => order, order => desk.Status(order).Label());

    // snippet: inherited-follows
    /// <summary>
    /// The spec backed out of the desk: what the code does, not what it should.
    /// </summary>
    public static Spec<TradingDesk> CheckThenExecute() =>
        Spec("CheckThenExecute",
            (TradingDesk desk) => new
            {
                position = desk.Position,
                status = Statuses(desk),
            },
            desk => true);

    /// <summary>
    /// The desk's steps, named as the spec names them, on any of three orders.
    /// </summary>
    public static Steps<TradingDesk> TheInheritedDesk()
    {
        var orders = Elements(Orders);
        return Steps(() => new TradingDesk(80, 15, 100))
            .Step("check", orders,
                (TradingDesk desk, string order) => desk.Check(order))
            .Step("execute", orders,
                (TradingDesk desk, string order) => desk.Execute(order));
    }
    // end snippet

    // snippet: inherited-reserve
    /// <summary>
    /// What spec Reserve calls reserved: 15 for each approved order not yet
    /// executed. The inherited desk keeps no such number, but it holds the
    /// capacity all the same.
    /// </summary>
    public static long Reserved(TradingDesk desk) =>
        15 * Orders.Count(order => desk.Status(order) == DeskStatus.Approved);

    /// <summary>
    /// Spec Reserve, the intended design, with the inherited desk's state.
    /// </summary>
    public static Spec<TradingDesk> ReserveSpec() =>
        Spec("Reserve",
            (TradingDesk desk) => new
            {
                position = desk.Position,
                reserved = Reserved(desk),
                status = Statuses(desk),
            },
            desk => true);

    /// <summary>The inherited desk's check is where the design reserves.</summary>
    public static Steps<TradingDesk> AsTheDesignNamesIt()
    {
        var orders = Elements(Orders);
        return Steps(() => new TradingDesk(80, 15, 100))
            .Step("reserve", orders,
                (TradingDesk desk, string order) => desk.Check(order))
            .Step("execute", orders,
                (TradingDesk desk, string order) => desk.Execute(order));
    }
    // end snippet
}

public class InheritedDeskTests
{
    // snippet: inherited-follows-test
    [Fact]
    public void TheDeskFollowsTheSpecBackedOutOfIt()
    {
        ForAll(InheritedSteps.TheInheritedDesk())
            .Follows(InheritedSteps.CheckThenExecute());
    }
    // end snippet
}

[FailsOnPurpose("inherited")]
public class InheritedDesignTests
{
    // snippet: inherited-reserve-test
    [Fact]
    public void TheInheritedDeskDoesntFollowTheDesign()
    {
        ForAll(InheritedSteps.AsTheDesignNamesIt())
            .Follows(InheritedSteps.ReserveSpec());
    }
    // end snippet
}

public class InheritedPageTests
{
    [Fact]
    public void Each_failure_the_page_shows()
    {
        Assert.SkipWhen(Tlc.Jar is null, Tlc.Skipped);
        Failing.Capture(
            "inherited",
            new Failing("design", "Inherited.InheritedDesignTests.TheInheritedDeskDoesntFollowTheDesign") { Under = Tlc.Setting() });
    }

    [Fact]
    public void Each_pass_the_page_shows() =>
        Passing.Capture(
            "inherited-passes",
            new Failing("follows", "Inherited.InheritedDeskTests.TheDeskFollowsTheSpecBackedOutOfIt"));
}
