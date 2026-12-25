using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Proptastic.Report;
using Xunit;
using static Proptastic.Tests.Contract.Contract;

namespace Proptastic.Tests.Report;

/// <summary>Escaping held to the contract's <c>escaping</c> and to the Unicode data the table is written from.</summary>
public class EscapingTests
{
    [Fact]
    public void The_table_is_the_contracts_unicode()
    {
        Assert.Equal(Escaping.Unicode, (string)Section("escaping", "unicode")!);
    }

    [Fact]
    public void The_table_is_the_unicode_data_range_for_range()
    {
        Assert.Equal(FromUnicodeData(), Escaping.Ranges);
    }

    [Fact]
    public void Each_golden_point_is_escaped_as_the_contract_says()
    {
        foreach (var golden in Section("escaping", "golden").AsArray())
        {
            var point = int.Parse((string)golden!["point"]!, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            Assert.Equal(((string)golden["point"]!, (bool)golden["escaped"]!), ((string)golden["point"]!, Escaping.Escaped(point)));
        }
    }

    [Fact]
    public void Each_short_escape_is_the_contracts()
    {
        foreach (var escape in Section("escaping", "short").AsArray())
        {
            var point = int.Parse((string)escape!["point"]!, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            Assert.Equal("\"" + (string)escape["escape"]! + "\"", Escaping.Quoted(char.ConvertFromUtf32(point)));
        }
    }

    [Fact]
    public void A_string_is_quoted_as_csharp_writes_it()
    {
        Assert.Equal("\"a\\u202eb\\\"\\\\\"", Escaping.Quoted("a\u202eb\"\\"));
        Assert.Equal("\"\\U000e0001\"", Escaping.Quoted("\U000E0001"));
        Assert.Equal("\"😀\"", Escaping.Quoted("😀"));
    }

    [Fact]
    public void A_lone_surrogate_is_escaped_not_replaced()
    {
        Assert.Equal("\"\\ud800x\"", Escaping.Quoted("\ud800x"));
    }

#if !PROPTASTIC_PORTABLE
    [Fact]
    public void A_pinned_string_is_its_literal_on_dotnet()
    {
        Assert.Equal("\"\\ud800x\"", Escaping.Pinned("\ud800x"));
    }
#endif

    /// <summary>The ranges of Unicode's data in the categories escaped, those that touch joined.</summary>
    private static List<(int First, int Last)> FromUnicodeData()
    {
        string[] categories = ["Cc", "Cf", "Cs", "Co", "Cn", "Zl", "Zp"];
        var ranges = File.ReadLines(PathOf("unicode/DerivedGeneralCategory-16.0.0.txt"))
            .Select(line => line.Split('#')[0].Split(';', StringSplitOptions.TrimEntries))
            .Where(fields => fields.Length == 2 && categories.Contains(fields[1]))
            .Select(fields => fields[0].Split(".."))
            .Select(points => (First: Hex(points[0]), Last: Hex(points[^1])))
            .Order();
        var joined = new List<(int First, int Last)>();
        foreach (var range in ranges)
        {
            if (joined.Count > 0 && joined[^1].Last + 1 >= range.First)
            {
                joined[^1] = (joined[^1].First, Math.Max(joined[^1].Last, range.Last));
            }
            else
            {
                joined.Add(range);
            }
        }
        return joined;
    }

    private static int Hex(string digits) => int.Parse(digits, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
}
