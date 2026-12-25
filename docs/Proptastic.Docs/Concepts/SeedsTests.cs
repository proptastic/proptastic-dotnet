// Seeds and replay: a seed written in decimal, refused with what it meant to say, and a failure's
// rerun line in the CLI's words.
using Proptastic.Docs.Support;
using Xunit;
using static Proptastic.Properties;

namespace Concepts;

[FailsOnPurpose("seeds")]
public class SeedsTests
{
    [Fact]
    public void ADecimalSeed()
    {
        ForAll(Integers()).Check(number => Assert.True(Math.Abs((long)number) >= 0));
    }
}

public class SeedsPageTests
{
    [Fact]
    public void The_failures_are_the_seeds_pages() =>
        Failing.Capture(
            "seeds",
            new("a-decimal-seed", "Concepts.SeedsTests.ADecimalSeed", "12345"),
            new("rerun-with-the-cli", "Concepts.ReadingTests.ABasketCostsUnderAThousand")
            {
                Under = new Dictionary<string, string> { ["PROPTASTIC_COMMANDS"] = "proptastic" },
            });
}
