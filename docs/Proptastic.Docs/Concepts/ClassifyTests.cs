// Classify and require: how often each kind of basket came up, a share asked for that a run falls
// short of, one it can't tell either way, and the one basket an example checks every run.
using Proptastic.Docs.Support;
using Xunit;
using static Proptastic.Properties;

namespace Concepts;

public partial class DrawingTests
{
    // snippet: see-the-draws
    [Fact]
    public void QuantitiesReachBothEnds()
    {
        ForAll(Quantities())
            .Check(quantity =>
            {
                Classify(quantity == 1, "the least");
                Classify(quantity == 10_000, "the most");
                Classify(quantity > 1 && quantity < 10_000, "between");
            });
    }
    // end snippet
}

public class ClassifyTests
{
    static int Total(List<int> basket) => basket.Sum();

    // snippet: require-full-baskets
    [Fact, FailsOnPurpose("classify")]
    public void FullBasketsComeUp()
    {
        ForAll(Lists(Integers().AtLeast(1).AtMost(99)))
            .Check(basket =>
            {
                Require(20, basket.Count >= 20, "twenty items or more");
                Assert.True(Total(basket) >= basket.Count);
            });
    }
    // end snippet

    // snippet: require-eighteen
    [Fact]
    public void BasketsOfEighteenComeUp()
    {
        ForAll(Lists(Integers().AtLeast(1).AtMost(99)))
            .Check(basket =>
            {
                Require(10, basket.Count >= 18, "eighteen items or more");
                Assert.True(Total(basket) >= basket.Count);
            });
    }
    // end snippet

    // snippet: require-longer-baskets
    [Fact]
    public void FullBasketsComeUpWhenBasketsAreLonger()
    {
        ForAll(Lists(Integers().AtLeast(1).AtMost(99)).AverageSize(20))
            .Check(basket =>
            {
                Require(10, basket.Count >= 20, "twenty items or more");
                Assert.True(Total(basket) >= basket.Count);
            });
    }
    // end snippet

    // snippet: require-an-example
    [Fact]
    public void AFullBasketIsCheckedEveryRun()
    {
        ForAll(Lists(Integers().AtLeast(1).AtMost(99)))
            .Example(Enumerable.Repeat(99, 20).ToList())
            .Check(basket => Assert.True(Total(basket) >= basket.Count));
    }
    // end snippet
}

public class ClassifyPageTests
{
    [Fact]
    public void The_failures_are_the_classify_pages() =>
        Failing.Capture("classify", new Failing("full-baskets", "Concepts.ClassifyTests.FullBasketsComeUp"));

    [Fact]
    public void The_passes_are_the_classify_pages() =>
        Passing.Capture("classify-passes", new Failing("eighteen", "Concepts.ClassifyTests.BasketsOfEighteenComeUp"));
}
