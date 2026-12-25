using Xunit;

namespace Proptastic.Tests;

public class SeedTests
{
    [Theory]
    [InlineData("0x5eed", 0x5eedUL)]
    [InlineData("0X5EED", 0x5eedUL)]
    [InlineData(" 0x1 ", 1UL)]
    [InlineData("0xffffffffffffffff", ulong.MaxValue)]
    [InlineData("0x0", 0UL)]
    public void Reads_hex(string text, ulong value) => Assert.Equal(new Seed(value), Seed.Parse(text));

    [Theory]
    [InlineData("12345")]
    [InlineData("5eed")]
    [InlineData("0x")]
    [InlineData("0x10000000000000000")]
    [InlineData("0x00000000000000001")]
    [InlineData("0xg")]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("-0x1")]
    [InlineData("0x-1")]
    [InlineData("0x+1")]
    [InlineData("0x\uFF11")]
    [InlineData("0x 1")]
    public void Refuses_anything_else(string text) => Assert.Null(Seed.Parse(text));

    [Theory]
    [InlineData(0x5eedUL, "0x5eed")]
    [InlineData(0UL, "0x0")]
    [InlineData(ulong.MaxValue, "0xffffffffffffffff")]
    public void Prints_as_failures_do(ulong value, string text) =>
        Assert.Equal(text, new Seed(value).ToString());

    [Fact]
    public void Prints_what_it_reads()
    {
        foreach (var value in new[] { 0UL, 1UL, 0x5eedUL, 1UL << 63, ulong.MaxValue })
        {
            Assert.Equal(new Seed(value), Seed.Parse(new Seed(value).ToString()));
        }
    }

    [Fact]
    public void A_bare_number_is_offered_both_ways() =>
        Assert.Equal(
            "proptastic: PROPTASTIC_SEED is 12345, which isn't a seed. Seeds are 0x and hex digits,"
            + " as failures print them.\n  PROPTASTIC_SEED=0x12345\n  (or 0x3039, if 12345 was decimal)",
            Seed.Refusal("12345", "PROPTASTIC_SEED"));

    [Fact]
    public void Hex_without_its_prefix_is_given_one() =>
        Assert.Equal(
            "proptastic: PROPTASTIC_SEED is 5EED, which isn't a seed. Seeds are 0x and hex digits,"
            + " as failures print them.\n  PROPTASTIC_SEED=0x5eed",
            Seed.Refusal("5EED", "PROPTASTIC_SEED"));

    [Fact]
    public void Anything_else_is_shown_a_seed() =>
        Assert.Equal(
            "proptastic: PROPTASTIC_SEED is empty, which isn't a seed. Seeds are 0x and hex digits,"
            + " as failures print them.\n  PROPTASTIC_SEED=0x5eed",
            Seed.Refusal("", "PROPTASTIC_SEED"));

    [Fact]
    public void A_test_is_offered_its_rerun_line_with_the_seed_meant() =>
        Assert.Equal(
            "proptastic: PROPTASTIC_SEED is 12345, which isn't a seed. Seeds are 0x and hex digits,"
            + " as failures print them.\n  PROPTASTIC_SEED=0x12345 dotnet test --filter-method 'Shop.Tests.Totals'"
            + "\n  (or 0x3039, if 12345 was decimal)",
            Seed.Refusal("12345", "PROPTASTIC_SEED", seed => $"PROPTASTIC_SEED={seed} dotnet test --filter-method 'Shop.Tests.Totals'"));
}
