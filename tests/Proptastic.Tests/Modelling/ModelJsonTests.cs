using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Numerics;
using System.Text.Json.Serialization;
using Proptastic.Modelling;
using Proptastic.Tests.Isolation;
using Xunit;

namespace Proptastic.Tests.Modelling;

/// <summary>A model's JSON (decision 33; the <c>modelJson</c> binding, E15): what each C# value is written as, how a model's line is read, and when the model's answer is the code's.</summary>
public class ModelJsonTests
{
    private static string Line(object? value) => Written.Of(value).Line;

    private static bool Allows(string model, ModelJson code) => code.Allows(Read.Of(model));

    private enum Side
    {
        Buy,
        [JsonStringEnumMemberName("SELL")]
        Sell,
    }

    private sealed record Trade(string Symbol, Side Side, long Quantity);

    private sealed record Tagged([property: JsonPropertyName("the_name")] string Name);

    private abstract record Order;

    private sealed record Deposit(long Amount) : Order;

    private sealed record Close : Order;

    [Trait(Needs.Trait, Needs.NetTypes)]
    [Fact]
    public void Every_whole_number_is_exact_and_every_other_number_floating_point()
    {
        Assert.Equal("[1,-2,3,4,5,6,7,8]", Line(new object[] { (byte)1, (sbyte)-2, (short)3, (ushort)4, 5, 6u, 7L, 8ul }));
        Assert.Equal("18446744073709551615", Line(ulong.MaxValue));
        Assert.Equal("170141183460469231731687303715884105727", Line(Int128.MaxValue));
        Assert.Equal("340282366920938463463374607431768211455", Line(UInt128.MaxValue));
        Assert.Equal("123456789012345678901234567890", Line(BigInteger.Parse("123456789012345678901234567890", System.Globalization.CultureInfo.InvariantCulture)));
        Assert.Equal("[1.5,0.25,2.5]", Line(new object[] { 1.5, 0.25f, 2.5m }));
    }

    [Theory]
    [InlineData(1.0, "1.0")]
    [InlineData(100.0, "100.0")]
    [InlineData(1234.5, "1234.5")]
    [InlineData(0.001, "0.001")]
    [InlineData(0.0001, "0.0001")]
    [InlineData(0.00015, "0.00015")]
    [InlineData(0.00001, "1e-5")]
    [InlineData(1.5e-5, "1.5e-5")]
    [InlineData(1e15, "1000000000000000.0")]
    [InlineData(1e16, "1e16")]
    [InlineData(1.2345e20, "1.2345e20")]
    [InlineData(-0.0, "-0.0")]
    [InlineData(0.1, "0.1")]
    [InlineData(double.NaN, "NaN")]
    [InlineData(double.NegativeInfinity, "-Infinity")]
    public void A_floating_point_number_is_its_fewest_digits_with_a_point_or_an_exponent(double value, string written)
    {
        Assert.Equal(written, Floats.Written(value));
    }

    [Trait(Needs.Trait, Needs.NetTypes)]
    [Fact]
    public void Text_dates_and_enums_are_strings()
    {
        Assert.Equal("[\"x\",\"c\",\"2000-02-29\",\"PT25H\",\"Buy\",\"SELL\"]", Line(new object[] { "x", 'c', new DateOnly(2000, 2, 29), TimeSpan.FromHours(25), Side.Buy, Side.Sell }));
        Assert.Equal("\"12:30:00\"", Line(new TimeOnly(12, 30, 0)));
        Assert.Equal(
            ["PT0S", "PT1H30M", "PT1.5S", "PT-1M-30S", "PT-0.5S", "PT0.0000001S"],
            new[] { TimeSpan.Zero, TimeSpan.FromMinutes(90), TimeSpan.FromSeconds(1.5), TimeSpan.FromSeconds(-90), TimeSpan.FromSeconds(-0.5), TimeSpan.FromTicks(1) }.Select(Written.Iso));
    }

    [Fact]
    public void A_record_is_an_object_of_its_properties_and_a_variant_is_tagged()
    {
        Assert.Equal("""{"symbol":"ACME","side":"Buy","quantity":5}""", Line(new Trade("ACME", Side.Buy, 5)));
        Assert.Equal("""{"the_name":"x"}""", Line(new Tagged("x")));
        Assert.Equal("""{"Deposit":{"amount":5}}""", Line(new Deposit(5)));
        Assert.Equal("\"Close\"", Line(new Close()));
    }

    [Fact]
    public void A_set_is_marked_a_list_and_a_tuple_are_arrays_and_a_map_is_an_object()
    {
        var set = Written.Of(new HashSet<int> { 1, 2 });
        Assert.IsType<ModelJson.SetOf>(set);
        Assert.IsType<ModelJson.SetOf>(Written.Of(ImmutableSortedSet.Create(1, 2)));
        Assert.Equal("[1,2]", Line(new List<int> { 1, 2 }));
        Assert.Equal("[1,\"a\"]", Line((1, "a")));
        Assert.Equal("""{"1":true,"2":false}""", Line(new Dictionary<int, bool> { [2] = false, [1] = true }));
        Assert.Equal("""{"Buy":1}""", Line(new Dictionary<Side, int> { [Side.Buy] = 1 }));
        Assert.Equal("null", Line(null));
        Assert.Equal("[3,null]", Line(new int?[] { 3, null }));
        var refused = Assert.Throws<NotWritten>(() => Line(new Dictionary<double, int> { [1.5] = 1 }));
        Assert.Equal("a map's key is written as a string, a number or an enum's name, not 1.5", refused.Message);
    }

    [Fact]
    public void A_string_escapes_what_a_reader_couldnt_see_and_keeps_a_lone_surrogate()
    {
        Assert.Equal("\"a\\\"b\\\\c\\nd\\re\\tf\"", Line("a\"b\\c\nd\re\tf"));
        Assert.Equal("\"\\u0000\\u0008\\u202eé\"", Line("\u0000\u0008\u202eé"));
        Assert.Equal("\"\\udb40\\udc01\"", Line("\U000e0001"));
        Assert.Equal("\"\\ud83d!\"", Line("\ud83d!"));
        Assert.Equal("\"😀\"", Line("😀"));
    }

    [Fact]
    public void A_line_reads_whole_numbers_exactly_at_any_size()
    {
        const string Huge = "123456789012345678901234567890123456789012345678901234567890";
        Assert.Equal(Huge, Read.Of(Huge).Line);
        Assert.IsType<ModelJson.Whole>(Read.Of("-0"));
        Assert.Equal(new ModelJson.Float(1.5), Read.Of("1.5"));
        Assert.Equal(new ModelJson.Float(-2000), Read.Of("-2e3"));
        Assert.ThrowsAny<Json.JsonException>(() => Read.Of("[1,"));
    }

    [Fact]
    public void A_value_is_written_compactly_on_the_line_and_spaced_for_people()
    {
        var value = Read.Of("""{"a": [1, 2], "b": "x", "c": false}""");
        Assert.Equal("""{"a":[1,2],"b":"x","c":false}""", value.Line);
        Assert.Equal("""{"a": [1, 2], "b": "x", "c": false}""", value.Shown);
        Assert.Equal("x", value["b"]!.Text);
        Assert.Null(value["d"]);
    }

    [Fact]
    public void An_answer_is_the_same_when_its_json_is()
    {
        var oneTwo = Written.Of(new List<int> { 1, 2 });
        Assert.True(Allows("5", Written.Of(5)));
        Assert.False(Allows("5", Written.Of(6)));
        Assert.False(Allows("5", Written.Of(5.0)));
        Assert.True(Allows("5.0", Written.Of(5.0)));
        Assert.True(Allows("null", ModelJson.Null));
        Assert.False(Allows("null", Written.Of(false)));
        Assert.True(Allows("[1,2]", oneTwo));
        Assert.False(Allows("[2,1]", oneTwo));
        Assert.False(Allows("[1]", oneTwo));
        Assert.False(Allows("{}", oneTwo));
    }

    [Fact]
    public void Floating_point_answers_are_the_same_as_javas_doubles_are()
    {
        var nan = new ModelJson.Float(double.NaN);
        Assert.True(nan.Allows(new ModelJson.Float(BitConverter.Int64BitsToDouble(BitConverter.DoubleToInt64Bits(double.NaN) | 1))));
        Assert.False(nan.Allows(new ModelJson.Float(1)));
        Assert.False(new ModelJson.Float(0.0).Allows(new ModelJson.Float(-0.0)));
        Assert.True(new ModelJson.Float(-0.0).Allows(new ModelJson.Float(-0.0)));
    }

    [Fact]
    public void A_set_is_the_same_members_in_any_order_each_once_and_an_object_its_members_in_any_order()
    {
        var code = Written.Of(new HashSet<int> { 1, 2 });
        Assert.True(Allows("[2,1]", code));
        Assert.True(Allows("[1,2,1]", code));
        Assert.False(Allows("[1]", code));
        Assert.False(Allows("[1,2,3]", code));
        Assert.True(Allows("""{"s":[2,1]}""", new ModelJson.Obj([("s", code)])));
        var trade = Written.Of(new Trade("ACME", Side.Buy, 5));
        Assert.True(Allows("""{"quantity":5,"symbol":"ACME","side":"Buy"}""", trade));
        Assert.False(Allows("""{"quantity":5,"symbol":"ACME"}""", trade));
        Assert.False(Allows("""{"quantity":5,"symbol":"ACME","side":"Buy","extra":1}""", trade));
    }
}
