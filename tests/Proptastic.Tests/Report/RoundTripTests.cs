using System;
using System.Globalization;
using Proptastic.Report;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Report;

/// <summary>
/// A number as the library writes it with no runtime's formatter, held to what .NET 10's writes:
/// Unity's Mono writes .NET Framework's digits, and throws reading past <c>double.MaxValue</c>.
/// </summary>
public class RoundTripTests
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    [Fact]
    public void Each_double_is_written_as_dotnet_10s_round_trip_format_writes_it()
    {
        ForAll(Integers<long>()).Tries(20_000).Check(bits =>
        {
            var number = BitConverter.Int64BitsToDouble(bits);
            Assert.Equal(number.ToString("R", Invariant), Floating.RoundTrip(number));
        });
        ForAll(Doubles()).Tries(20_000).Check(number => Assert.Equal(number.ToString("R", Invariant), Floating.RoundTrip(number)));
    }

    [Fact]
    public void Each_float_is_written_as_dotnet_10s_round_trip_format_writes_it()
    {
        ForAll(Integers<int>()).Tries(20_000).Check(bits =>
        {
            var number = BitConverter.Int32BitsToSingle(bits);
            Assert.Equal(number.ToString("R", Invariant), Floating.RoundTrip(number));
        });
        ForAll(Floats()).Tries(20_000).Check(number => Assert.Equal(number.ToString("R", Invariant), Floating.RoundTrip(number)));
    }

    [Theory]
    [InlineData(double.MaxValue, "1.7976931348623157E+308")]
    [InlineData(double.Epsilon, "5E-324")]
    [InlineData(2.2250738585072014E-308, "2.2250738585072014E-308")]
    [InlineData(1e23, "1E+23")]
    [InlineData(0.30000000000000004, "0.30000000000000004")]
    [InlineData(-0.0, "-0")]
    [InlineData(1e16, "10000000000000000")]
    [InlineData(1e17, "1E+17")]
    [InlineData(0.0001, "0.0001")]
    [InlineData(0.00001, "1E-05")]
    public void An_edge_is_written_as_dotnet_10_writes_it(double number, string written) =>
        Assert.Equal(written, Floating.RoundTrip(number));
}
