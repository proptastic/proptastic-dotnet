using System;
using System.Collections.Generic;
using Proptastic.Report;
using Proptastic.Running;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Running;

/// <summary><c>PROPTASTIC_NUMBERS=decimal</c>: every whole number in decimal, as another tool writes it (decision 206).</summary>
public class NumbersTests
{
    private static IDisposable Decimal() => Settings.Within(new Dictionary<string, string> { ["PROPTASTIC_NUMBERS"] = "decimal" });

    public static TheoryData<object, string, string> InDecimal => new()
    {
        { int.MaxValue, "2147483647", "2147483647" },
        { int.MaxValue - 2, "2147483645", "2147483645" },
        { long.MaxValue, "9223372036854775807", "9223372036854775807L" },
        { long.MinValue, "-9223372036854775808", "-9223372036854775808L" },
        { uint.MaxValue, "4294967295", "4294967295U" },
        { ulong.MaxValue, "18446744073709551615", "18446744073709551615UL" },
        { 0x2_0000, "131072", "131072" },
        { -0x2_0000L, "-131072", "-131072L" },
        { (ushort)65535, "65535", "(ushort)65535" },
        { 50, "50", "50" },
    };

    [Theory]
    [MemberData(nameof(InDecimal))]
    public void Each_number_is_shown_and_pinned_in_decimal_keeping_its_type(object number, string shown, string source)
    {
        using var said = Decimal();
        Assert.Equal((shown, source), WholeNumbers.Of(number));
    }

    [Fact]
    public void Named_is_the_default()
    {
        Assert.Equal(("int.MaxValue", "int.MaxValue"), WholeNumbers.Of(int.MaxValue));
        using var said = Settings.Within(new Dictionary<string, string> { ["PROPTASTIC_NUMBERS"] = "named" });
        Assert.Equal(("0x2_0000", "0x2_0000"), WholeNumbers.Of(0x2_0000));
    }

    [Fact]
    public void A_failure_writes_its_counterexample_and_pin_in_decimal()
    {
        using var said = Decimal();
        var failure = Assert.Throws<PropertyFailedException>(
            () => ForAll(Integers<long>()).Seed(1).Check(number => Assert.True(number < long.MaxValue - 5), "Big")).Report();
        Assert.Contains("number = 9223372036854775802\n", failure.ReplaceLineEndings("\n"), StringComparison.Ordinal);
        Assert.Contains("9223372036854775802L", failure, StringComparison.Ordinal);
        Assert.DoesNotContain("MaxValue", failure, StringComparison.Ordinal);
    }

    [Fact]
    public void Any_other_value_is_refused_as_the_property_starts()
    {
        using var said = Settings.Within(new Dictionary<string, string> { ["PROPTASTIC_NUMBERS"] = "hex" });
        Assert.Equal(
            "proptastic: PROPTASTIC_NUMBERS is hex, and takes named or decimal: how a failure writes a whole number at its type's bound or near a power of two",
            Assert.Throws<ArgumentException>(() => ForAll(Integers()).Check(number => { })).Message);
    }
}
