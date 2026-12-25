// The follow-a-model guide: the desk's decision follows a model run as a process of its own,
// which finds the order that exactly fills the limit.
using Proptastic;
using Proptastic.Docs.Support;
using Xunit;
using static Proptastic.Properties;

namespace DeskOrders;

[FailsOnPurpose("follows")]
public class DeskFollowsTheModelTests
{
    // snippet: follows-orders
    /// <summary>
    /// Orders whose limit is drawn near what they'd hold, so one that
    /// exactly fills it comes up.
    /// </summary>
    static Domain<Order> Orders() =>
        Domain(
            Integers<long>().AtLeast(0).AtMost(100),
            Integers<long>().AtLeast(1).AtMost(20),
            Integers<long>().AtLeast(-2).AtMost(2),
            (long held, long quantity, long slack) =>
            {
                var limit = held + quantity + slack;
                return new Order(held, quantity, limit);
            });
    // end snippet

    // snippet: follows-check
    /// <summary>The desk's model, a program of the docs' own.</summary>
    static Model DeskModel() => Command("dotnet", "models/desk/DeskModel.dll");

    [Fact]
    public void TheDeskFollowsTheModel()
    {
        ForAll(Orders()).Follows(DeskModel(), Approves);
    }

    /// <summary>
    /// What the desk says of an order: the answer the model is asked for.
    /// </summary>
    static bool Approves(Order order) =>
        Desk.CanExecute(order.Held, order.Quantity, order.Limit);
    // end snippet
}

public class SmallOrdersTests
{
    /// <summary>The desk's model, a program of the docs' own.</summary>
    static Model DeskModel() => Command("dotnet", "models/desk/DeskModel.dll");

    static bool Approves(Order order) =>
        Desk.CanExecute(order.Held, order.Quantity, order.Limit);

    // snippet: follows-unreachable
    /// <summary>Orders far below their limit: none can breach it.</summary>
    static Domain<Order> SmallOrders() =>
        Domain(
            Integers<long>().AtLeast(0).AtMost(10),
            Integers<long>().AtLeast(1).AtMost(10),
            (long held, long quantity) => new Order(held, quantity, 1_000));

    [Fact]
    public void SmallOrdersAllFit()
    {
        ForAll(SmallOrders())
            .Unreachable("breach", "these orders are all far below the limit")
            .Follows(DeskModel(), Approves);
    }
    // end snippet
}

public class FollowsPageTests
{
    [Fact]
    public void Each_failure_the_page_shows() =>
        Failing.Capture(
            "follows",
            new Failing("the-desk", "DeskOrders.DeskFollowsTheModelTests.TheDeskFollowsTheModel"));

    [Fact]
    public void Each_pass_the_page_shows() =>
        Passing.Capture(
            "follows-passes",
            new Failing("small-orders", "DeskOrders.SmallOrdersTests.SmallOrdersAllFit"));
}
