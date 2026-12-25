using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
#if !PROPTASTIC_PORTABLE
using System.Numerics;
#endif
using System.Text.Json.Nodes;
using Proptastic.Report;
using Proptastic.Tests.Contract;
using Proptastic.Tests.Isolation;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Report;

/// <summary>
/// Every type's numbers are written as the contract's model of decision 188 writes them, at the
/// rule's edges and between: the model's own answers at every edge it knows, then 10,000 tries for
/// each type, half of them at those edges.
/// </summary>
public class BoundNamesTests
{
    private const string NoCsharp =
        "The pinned serve has no answers for csharp: contract/serve/SHA256SUMS is older than the contract release that adds C#.";

    [Fact]
    public void Every_edge_is_written_as_the_model_writes_it()
    {
        Assert.SkipUnless(Serve.Runs, Serve.Skipped);
        var edges = Edges();
        Assert.True(edges.Count > 0, NoCsharp);
#if PROPTASTIC_PORTABLE
        // .NET Standard 2.1 has no Int128 or UInt128 to draw, so none to write
        edges = [.. edges.Where(edge => edge.Type is not ("Int128" or "UInt128"))];
#endif
        var differ = edges.Where(edge => WholeNumbers.Of(edge.Number) != (edge.Shown, edge.Source)).Take(5).ToList();
        Assert.Empty(differ);
    }

    [Fact]
    public void Each_int_is_the_models() => Followed<int>("int");

    [Fact]
    public void Each_long_is_the_models() => Followed<long>("long");

    [Fact]
    public void Each_uint_is_the_models() => Followed<uint>("uint");

    [Fact]
    public void Each_ulong_is_the_models() => Followed<ulong>("ulong");

    [Fact]
    public void Each_nint_is_the_models() => Followed<nint>("nint");

    [Fact]
    public void Each_nuint_is_the_models() => Followed<nuint>("nuint");

    [Fact]
    public void Each_short_is_the_models() => Followed<short>("short");

    [Fact]
    public void Each_ushort_is_the_models() => Followed<ushort>("ushort");

    [Fact]
    public void Each_sbyte_is_the_models() => Followed<sbyte>("sbyte");

    [Fact]
    public void Each_byte_is_the_models() => Followed<byte>("byte");

    [Trait(Needs.Trait, Needs.NetTypes)]
    [Fact]
    public void Each_Int128_is_the_models() => Followed<Int128>("Int128");

    [Trait(Needs.Trait, Needs.NetTypes)]
    [Fact]
    public void Each_UInt128_is_the_models() => Followed<UInt128>("UInt128");

    /// <summary>
    /// The tests above can fail: a mistake in one number, named from 100 away where the rule stops
    /// at 99, is found and shrunk to that number.
    /// </summary>
    [Fact]
    public void A_number_named_from_a_hundred_away_is_caught()
    {
        Assert.SkipUnless(Serve.Runs, Serve.Skipped);
        using var serve = Serve.Started("decision-188", "csharp", "int");
        var failure = Assert.Throws<PropertyFailedException>(() => Numbers<int>("int").Seed(1).Check(number =>
            Assert.Equal(serve.Ask(number), number == int.MaxValue - 100 ? ("int.MaxValue - 100", "int.MaxValue - 100") : WholeNumbers.Of(number))));
        Assert.Contains("shrunk counterexample: number = 2147483547\n", failure.Message, StringComparison.Ordinal);
    }

    private static void Followed<T>(string type)
#if PROPTASTIC_PORTABLE
        where T : struct, IFormattable
#else
        where T : IBinaryInteger<T>, IMinMaxValue<T>
#endif
    {
        Assert.SkipUnless(Serve.Runs, Serve.Skipped);
        using var serve = Serve.Started("decision-188", "csharp", type);
        Numbers<T>(type).Check(number => Assert.Equal(serve.Ask(number), WholeNumbers.Of(number)));
    }

    /// <summary>Whole numbers of a type, half of them at the model's edges for it.</summary>
    private static Property<T> Numbers<T>(string type)
#if PROPTASTIC_PORTABLE
        where T : struct, IFormattable
#else
        where T : IBinaryInteger<T>, IMinMaxValue<T>
#endif
    {
        T[] edges = [.. Edges().Where(edge => edge.Type == type).Select(edge => (T)edge.Number)];
        Assert.True(edges.Length > 0, NoCsharp);
        return ForAll(OneOf(Integers<T>(), Elements(edges))).Tries(10_000);
    }

    private static List<(string Type, object Number, string Shown, string Source)> Edges() =>
        [.. Serve.Lines("edges", "decision-188").Select(line => JsonNode.Parse(line)!)
            .Where(edge => (string)edge["edition"]! == "csharp")
            .Select(edge => ((string)edge["type"]!, Number((string)edge["type"]!, (string)edge["value"]!), (string)edge["shown"]!, (string)edge["pin"]!))];

    private static object Number(string type, string value) => type switch
    {
        "int" => int.Parse(value, CultureInfo.InvariantCulture),
        "long" => long.Parse(value, CultureInfo.InvariantCulture),
        "uint" => uint.Parse(value, CultureInfo.InvariantCulture),
        "ulong" => ulong.Parse(value, CultureInfo.InvariantCulture),
        "nint" => nint.Parse(value, CultureInfo.InvariantCulture),
        "nuint" => nuint.Parse(value, CultureInfo.InvariantCulture),
        "short" => short.Parse(value, CultureInfo.InvariantCulture),
        "ushort" => ushort.Parse(value, CultureInfo.InvariantCulture),
        "sbyte" => sbyte.Parse(value, CultureInfo.InvariantCulture),
        "byte" => byte.Parse(value, CultureInfo.InvariantCulture),
        "Int128" => Int128.Parse(value, CultureInfo.InvariantCulture),
        "UInt128" => UInt128.Parse(value, CultureInfo.InvariantCulture),
        _ => throw new ArgumentException($"no C# type {type}", nameof(type)),
    };
}
