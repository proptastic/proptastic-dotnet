using System;
using System.Globalization;
using System.Linq;
using Proptastic.Report;
using Xunit;
using static Proptastic.Tests.Contract.Contract;

namespace Proptastic.Tests.Report;

/// <summary>Decision 195: a finite double or float prints as JDK 19 and later write it, by the contract's goldens.</summary>
public class FloatingTests
{
    [Fact]
    public void Each_golden_prints_as_the_contract_says()
    {
        var goldens = Section("scalars", "printed", "golden").AsArray();
        Assert.NotEmpty(goldens);
        foreach (var golden in goldens)
        {
            var bits = ulong.Parse(((string)golden!["bits"]!)[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            var shown = (string)golden["scalar"]! switch
            {
                "f64" => Floating.Shown(BitConverter.UInt64BitsToDouble(bits)),
                "f32" => Floating.Shown(BitConverter.UInt32BitsToSingle((uint)bits)),
                var other => throw new InvalidOperationException($"the contract prints a scalar {other}"),
            };
            Assert.Equal(((string)golden["bits"]!, (string)golden["text"]!), ((string)golden["bits"]!, shown));
        }
    }

    [Fact]
    public void The_specials_print_as_java_prints_them()
    {
        string[] shown = [.. new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity, -0.0, 0.0 }.Select(Floating.Shown)];
        Assert.Equal(["NaN", "Infinity", "-Infinity", "-0.0", "0.0"], shown);
        Assert.Equal("-Infinity", Floating.Shown(float.NegativeInfinity));
    }

    [Theory]
    [InlineData(1e-5, "1.0E-5")]
    [InlineData(-0.0, "-0.0")]
    [InlineData(0.30000000000000004, "0.30000000000000004")]
    [InlineData(double.NaN, "double.NaN")]
    [InlineData(double.PositiveInfinity, "double.PositiveInfinity")]
    [InlineData(double.NegativeInfinity, "double.NegativeInfinity")]
    public void A_double_is_pinned_as_csharp_writes_it(double number, string written)
    {
        Assert.Equal(written, Floating.Written(number));
    }

    [Theory]
    [InlineData(2.4414062E-4f, "2.4414062E-4f")]
    [InlineData(1.4E-45f, "1.4E-45f")]
    [InlineData(-1.5f, "-1.5f")]
    [InlineData(float.NaN, "float.NaN")]
    [InlineData(float.NegativeInfinity, "float.NegativeInfinity")]
    public void A_float_is_pinned_as_csharp_writes_it(float number, string written)
    {
        Assert.Equal(written, Floating.Written(number));
    }

    /// <summary>A pinned literal reads back as the value it pins: C# parses a real literal as its parser does, rounded to nearest.</summary>
    [Fact]
    public void Each_finite_golden_reads_back_from_its_pin()
    {
        foreach (var golden in Section("scalars", "printed", "golden").AsArray())
        {
            var bits = ulong.Parse(((string)golden!["bits"]!)[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            if ((string)golden["scalar"]! == "f64")
            {
                var number = BitConverter.UInt64BitsToDouble(bits);
                Assert.Equal(bits, BitConverter.DoubleToUInt64Bits(double.Parse(Floating.Written(number), CultureInfo.InvariantCulture)));
            }
            else
            {
                var number = BitConverter.UInt32BitsToSingle((uint)bits);
                var read = float.Parse(Floating.Written(number).TrimEnd('f'), CultureInfo.InvariantCulture);
                Assert.Equal((uint)bits, BitConverter.SingleToUInt32Bits(read));
            }
        }
    }
}
