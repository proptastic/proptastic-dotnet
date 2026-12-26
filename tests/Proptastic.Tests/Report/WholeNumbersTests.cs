using System;
using System.Globalization;
using Proptastic.Report;
using Proptastic.Tests.Isolation;
using Xunit;

namespace Proptastic.Tests.Report;

/// <summary>
/// Decision 188 as the C# edition writes it: the 29 lines proptastic-contract#2 proposes for the
/// model's corpus. Once a contract release has C#, the serve comparison holds every form.
/// </summary>
public class WholeNumbersTests
{
    /// <summary>The corpus's numbers in decimal, or named by the bound they're near.</summary>
    public static TheoryData<object, string, string> InDecimal => new()
    {
        { 50, "50", "50" },
        { 50L, "50", "50L" },
        { 50U, "50", "50U" },
        { 50UL, "50", "50UL" },
        { (byte)255, "255", "(byte)255" },
        { (sbyte)-128, "-128", "(sbyte)-128" },
        { (short)-32768, "-32768", "(short)-32768" },
        { (ushort)65535, "65535", "(ushort)65535" },
        { (nint)(-5), "-5", "(nint)(-5)" },
        { (nuint)7, "7", "(nuint)7" },
        { int.MaxValue, "int.MaxValue", "int.MaxValue" },
        { int.MinValue + 1, "int.MinValue + 1", "int.MinValue + 1" },
        { 2147483547, "2147483547", "2147483547" },
        { long.MinValue + 2, "long.MinValue + 2", "long.MinValue + 2" },
        { ulong.MaxValue, "ulong.MaxValue", "ulong.MaxValue" },
        { nint.MaxValue - 2, "nint.MaxValue - 2", "nint.MaxValue - 2" },
        { nuint.MaxValue - 99, "nuint.MaxValue - 99", "nuint.MaxValue - 99" },
        { uint.MaxValue, "uint.MaxValue", "uint.MaxValue" },
    };

    /// <summary>The corpus's numbers in hexadecimal, from 2^17 on, grouped in fours.</summary>
    public static TheoryData<object, string, string> InHexadecimal => new()
    {
        { 4294967295UL, "0xFFFF_FFFF", "0xFFFF_FFFFUL" },
        { -131072L, "-0x2_0000", "-0x2_0000L" },
        { 131073, "0x2_0001", "0x2_0001" },
        { (nint)(-131072), "-0x2_0000", "(nint)(-0x2_0000)" },
        { unchecked((nuint)4294967296), "0x1_0000_0000", "unchecked((nuint)0x1_0000_0000)" },
        { 2147483648U, "0x8000_0000", "0x8000_0000U" },
        { (nint)0x7FFF_FFFF, "0x7FFF_FFFF", "(nint)0x7FFF_FFFF" },
        { unchecked((nint)0x8000_0000), "0x8000_0000", "unchecked((nint)0x8000_0000)" },
        { (nint)(-0x8000_0000), "-0x8000_0000", "(nint)(-0x8000_0000)" },
        { unchecked((nint)(-0x8000_0001)), "-0x8000_0001", "unchecked((nint)(-0x8000_0001))" },
        { (nuint)0xFFFF_FFFF, "0xFFFF_FFFF", "(nuint)0xFFFF_FFFF" },
    };

    [Theory]
    [MemberData(nameof(InDecimal))]
    [MemberData(nameof(InHexadecimal))]
    public void Each_number_is_shown_and_pinned_as_the_proposal_says(object number, string shown, string source)
    {
        Assert.Equal((shown, source), WholeNumbers.Of(number));
    }

    /// <summary>The 14 lines proptastic-contract#2 keeps for Int128 and UInt128, which C# pins by parsing.</summary>
    public static TheoryData<string, string, string, string> Wide => new()
    {
        { "Int128", "170141183460469231731687303715884105727", "Int128.MaxValue", "Int128.MaxValue" },
        { "Int128", "170141183460469231731687303715884105628", "Int128.MaxValue - 99", "Int128.MaxValue - 99" },
        { "Int128", "170141183460469231731687303715884105627", "170141183460469231731687303715884105627", "Int128.Parse(\"170141183460469231731687303715884105627\")" },
        { "Int128", "-170141183460469231731687303715884105728", "Int128.MinValue", "Int128.MinValue" },
        { "Int128", "-170141183460469231731687303715884105727", "Int128.MinValue + 1", "Int128.MinValue + 1" },
        { "Int128", "18446744073709551616", "0x1_0000_0000_0000_0000", "Int128.Parse(\"18446744073709551616\")" },
        { "Int128", "-18446744073709551616", "-0x1_0000_0000_0000_0000", "Int128.Parse(\"-18446744073709551616\")" },
        { "Int128", "-5", "-5", "Int128.Parse(\"-5\")" },
        { "UInt128", "340282366920938463463374607431768211455", "UInt128.MaxValue", "UInt128.MaxValue" },
        { "UInt128", "340282366920938463463374607431768211356", "UInt128.MaxValue - 99", "UInt128.MaxValue - 99" },
        { "UInt128", "340282366920938463463374607431768211355", "340282366920938463463374607431768211355", "UInt128.Parse(\"340282366920938463463374607431768211355\")" },
        { "UInt128", "18446744073709551617", "0x1_0000_0000_0000_0001", "UInt128.Parse(\"18446744073709551617\")" },
        { "UInt128", "18446744073709551615", "0xFFFF_FFFF_FFFF_FFFF", "UInt128.Parse(\"18446744073709551615\")" },
        { "UInt128", "7", "7", "UInt128.Parse(\"7\")" },
    };

    [Trait(Needs.Trait, Needs.NetTypes)]
    [Theory]
    [MemberData(nameof(Wide))]
    public void Each_128_bit_number_is_shown_and_pinned_as_the_proposal_says(string type, string value, string shown, string source)
    {
        object number = type == "Int128"
            ? Int128.Parse(value, CultureInfo.InvariantCulture)
            : UInt128.Parse(value, CultureInfo.InvariantCulture);
        Assert.Equal((shown, source), WholeNumbers.Of(number));
    }

    [Fact]
    public void The_least_of_a_signed_type_far_from_its_bound_is_in_hex()
    {
        Assert.Equal(("-0x8000_0000", "-0x8000_0000L"), WholeNumbers.Of((long)int.MinValue));
    }
}
