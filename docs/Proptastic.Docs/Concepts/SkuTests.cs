// How values are drawn: a SKU drawn from a regular expression, which a buggy parser can't read back.
using System.Globalization;
using Proptastic;
using Proptastic.Docs.Support;
using Xunit;
using static Proptastic.Properties;

namespace Concepts;

/// <summary>A stock-keeping unit, three letters and four digits, read and written back.</summary>
public sealed record Sku(string Letters, int Number)
{
    public static Sku Parse(string text) => new(text[..3], int.Parse(text[4..], CultureInfo.InvariantCulture));

    public string Text => $"{Letters}-{Number}";
}

[FailsOnPurpose("drawing")]
public class SkuTests
{
    // snippet: skus
    static Domain<string> Skus() => Strings().Matching("[A-Z]{3}-[0-9]{4}");
    // end snippet

    // snippet: sku-round-trip
    [Fact]
    public void ASkuReadsBackAsWritten()
    {
        ForAll(Skus()).Check(sku => Assert.Equal(sku, Sku.Parse(sku).Text));
    }
    // end snippet
}

[FailsOnPurpose("drawing")]
public class RequireTests
{
    // snippet: half-the-baskets
    [Fact]
    public void HalfTheLongerBasketsHoldTwenty()
    {
        ForAll(Lists(Integers().AtLeast(1).AtMost(99)).AverageSize(20))
            .Check(basket =>
                Require(50, basket.Count >= 20, "twenty items or more"));
    }
    // end snippet
}

public class DrawingPageTests
{
    [Fact]
    public void The_failures_are_the_drawing_pages() =>
        Failing.Capture(
            "drawing",
            new("sku", "Concepts.SkuTests.ASkuReadsBackAsWritten"),
            new("half-the-baskets", "Concepts.RequireTests.HalfTheLongerBasketsHoldTwenty"));
}
