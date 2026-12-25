using System;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Proptastic.Running;
using Proptastic.Tests.Contract;
using Xunit;
using static Proptastic.Properties;
using static Proptastic.Tests.Contract.Contract;

namespace Proptastic.Tests.Running;

/// <summary>The name a test framework shows a test by, beside its own (decision 180).</summary>
public class DisplayNameTests
{
    private static string Kept => Settings.Said("PROPTASTIC_DIR")!;

    private static JsonNode Event() =>
        JsonNode.Parse(File.ReadAllText(Assert.Single(Directory.GetFiles(Path.Combine(Kept, "events")))))!;

    private static JsonNode Manifest() => JsonNode.Parse(File.ReadAllText(Path.Combine(Kept, "properties.json")))!;

    private static Schema SchemaOf(string name) =>
        new(JsonNode.Parse(File.ReadAllText(PathOf($"contract/schemas/{name}/v1.json")))!);

    [Fact(DisplayName = "sorting keeps every element")]
    public void Keeps_size_named()
    {
        var failure = Assert.Throws<PropertyFailedException>(() => ForAll(Integers()).Seed(0x5eed).Check(number => Assert.True(number < 100)));
        Assert.StartsWith("Keeps_size_named (\"sorting keeps every element\") failed after ", failure.Report(), StringComparison.Ordinal);
        var failed = Event();
        Assert.Empty(SchemaOf("events").Problems(failed));
        Assert.Equal(
            ["schema", "edition", "reason", "property", "displayName", "run"],
            failed.AsObject().Select(field => field.Key).Take(6));
        Assert.Equal("DisplayNameTests#Keeps_size_named", (string)failed["property"]!);
        Assert.Equal("sorting keeps every element", (string)failed["displayName"]!);
        Assert.Equal("sorting keeps every element", (string)Manifest()["properties"]![0]!["displayName"]!);
    }

    [Theory(DisplayName = "a \"quoted\"\u202e name")]
    [InlineData(1)]
    public void Escaped_as_a_csharp_string(int unused)
    {
        _ = unused;
        var failure = Assert.Throws<PropertyFailedException>(() => ForAll(Integers()).Seed(0x5eed).Check(number => Assert.True(number < 100)));
        Assert.StartsWith("Escaped_as_a_csharp_string (\"a \\\"quoted\\\"\\u202e name\") failed after ", failure.Report(), StringComparison.Ordinal);
    }

    [Fact]
    public void A_test_given_no_name_shows_none_and_its_event_has_none()
    {
        ForAll(Integers()).Seed(0x5eed).Check(number => { });
        var passed = Event();
        Assert.Null(passed["displayName"]);
        Assert.False(passed.AsObject().ContainsKey("displayName"));
        Assert.Null(Manifest()["properties"]![0]!["displayName"]);
        Assert.Empty(SchemaOf("manifest").Problems(Manifest()));
        Assert.Empty(SchemaOf("events").Problems(passed));
    }

    [Fact]
    public void MSTests_and_NUnits_are_read_by_their_attributes_names()
    {
        var mstest = Assert.Throws<PropertyFailedException>(
            () => ForAll(Integers()).Seed(0x5eed).Check(number => Assert.True(number < 100), nameof(Shown_by_MSTest))).Report();
        Assert.StartsWith("Shown_by_MSTest (\"by MSTest\") failed", mstest, StringComparison.Ordinal);
        using var own = Isolation.OwnFoldersAttribute.Fresh();
        var nunit = Assert.Throws<PropertyFailedException>(
            () => ForAll(Integers()).Seed(0x5eed).Check(number => Assert.True(number < 100), nameof(Shown_by_NUnit))).Report();
        Assert.StartsWith("Shown_by_NUnit (\"by NUnit\") failed", nunit, StringComparison.Ordinal);
    }

    [TestMethod(DisplayName = "by MSTest")]
    internal static void Shown_by_MSTest()
    {
    }

    [Test(Description = "by NUnit")]
    internal static void Shown_by_NUnit()
    {
    }

    /// <summary>MSTest's attribute as proptastic finds it: by its name.</summary>
    [AttributeUsage(AttributeTargets.Method)]
    private sealed class TestMethodAttribute : Attribute
    {
        public string? DisplayName { get; set; }
    }

    /// <summary>NUnit's, the same way.</summary>
    [AttributeUsage(AttributeTargets.Method)]
    private sealed class TestAttribute : Attribute
    {
        public string? Description { get; set; }
    }
}
