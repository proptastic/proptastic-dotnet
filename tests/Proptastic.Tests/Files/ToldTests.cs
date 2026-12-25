using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Proptastic.Running;
using Proptastic.Tests.Contract;
using Xunit;
using static Proptastic.Properties;
using static Proptastic.Tests.Contract.Contract;

namespace Proptastic.Tests.Files;

/// <summary>The manifest and the events a run leaves, held to the contract's schemas, byte for byte.</summary>
public class ToldTests
{
    private static string Kept => Settings.Said("PROPTASTIC_DIR")!;

    private static Schema SchemaOf(string name) =>
        new(JsonNode.Parse(File.ReadAllText(PathOf($"contract/schemas/{name}/v1.json")))!);

    private static JsonNode Event() =>
        JsonNode.Parse(File.ReadAllText(Assert.Single(Directory.GetFiles(Path.Combine(Kept, "events")))))!;

    private static int Line([CallerLineNumber] int line = 0) => line;

    private static JsonNode Manifest() => JsonNode.Parse(File.ReadAllText(Path.Combine(Kept, "properties.json")))!;

    [Theory]
    [InlineData("events")]
    [InlineData("manifest")]
    public void Each_schema_is_the_contracts_byte_for_byte(string name)
    {
        var copy = File.ReadAllBytes(PathOf($"contract/schemas/{name}/v1.json"));
        Assert.Equal((string?)Section("schemas", name, "sha256"), Convert.ToHexStringLower(SHA256.HashData(copy)));
    }

    [Fact]
    public void A_pass_leaves_its_line_in_the_manifest_and_its_event()
    {
        var called = Line() + 1;
        ForAll(Lists(Integers())).Seed(0x5eed).Tries(20).Check(xs => { });
        var manifest = Manifest();
        Assert.Empty(SchemaOf("manifest").Problems(manifest));
        var line = manifest["properties"]![0]!;
        Assert.Equal(
            ["id", "class", "method", "signature", "key", "domains", "seed", "seeded", "tries", "budget", "profile", "at", "task", "displayName"],
            line.AsObject().Select(field => field.Key));
        Assert.Equal(
            ("Proptastic.Tests.Files.ToldTests#A_pass_leaves_its_line_in_the_manifest_and_its_event", "chain", "0x5eed", 20),
            ((string)line["id"]!, (string)line["seeded"]!, (string)line["seed"]!, (int)line["tries"]!));
        Assert.Equal(("Files/ToldTests.cs", called), ((string)line["at"]!["path"]!, (int)line["at"]!["line"]!));
        var passed = Event();
        Assert.Empty(SchemaOf("events").Problems(passed));
        Assert.Equal(
            ("property-passed", "csharp", "ToldTests#A_pass_leaves_its_line_in_the_manifest_and_its_event", 20, 20),
            ((string)passed["reason"]!, (string)passed["edition"]!, (string)passed["property"]!, (int)passed["tries"]!, (int)passed["howSure"]!["passed"]!));
    }

    [Fact]
    public void A_chain_over_lines_leaves_its_ForAll_line_in_the_manifest()
    {
        var called = Line() + 1;
        ForAll(Lists(Integers()))
            .Seed(0x5eed)
            .Tries(20)
            .Check(xs => { });
        var line = Manifest()["properties"]![0]!;
        Assert.Equal(("Files/ToldTests.cs", called), ((string)line["at"]!["path"]!, (int)line["at"]!["line"]!));
    }

    [Fact]
    public void A_failure_leaves_its_event_with_its_counterexample_id_and_report()
    {
        var failing = Line() + 2;
        var failure = Assert.Throws<PropertyFailedException>(
            () => ForAll(Integers(), Integers()).Seed(1).Check((big, other) => Assert.True(big < int.MaxValue - 1)));
        var failed = Event();
        Assert.Equal(("Files/ToldTests.cs", failing), ((string)failed["location"]!["path"]!, (int)failed["location"]!["line"]!));
        Assert.Empty(SchemaOf("events").Problems(failed));
        var saved = File.ReadAllLines(Assert.Single(Directory.GetFiles(Path.Combine(Kept, "counterexamples"))));
        Assert.Equal(saved[0], "id=" + (string)failed["id"]!);
        Assert.Equal(failure.Report(), (string)failed["rendered"]!);
        Assert.Equal(["other"], failed["failsForAny"]!.AsArray().Select(name => (string)name!));
        Assert.Equal("2147483646", (string)failed["counterexample"]!["values"]![0]!["text"]!);
        Assert.Contains("int.MaxValue - 1", (string)failed["counterexample"]!["text"]!, StringComparison.Ordinal);
    }

    [Fact]
    public void A_typed_pins_event_keeps_the_using_it_needs_in_its_report()
    {
        // proptastic example reads the note from the report, as the pin is source alone
        var bank = Stateful.BankingSteps.Steps(() => new Stateful.Banked())
            .Deposit(Elements("alice"), Integers<long>().AtLeast(1).AtMost(3))
            .Withdraw(Integers<long>().AtLeast(1).AtMost(3), Elements("alice"))
            .Invariant("never overdrawn", banked => banked.Balances.Values.All(balance => balance >= 0));
        Assert.Throws<PropertyFailedException>(() => ForAll(bank).Seed(1).Check());
        var failed = Event();
        Assert.Equal(".Example(Withdraw(1L, \"alice\"))", (string)failed["pin"]!);
        Assert.Contains(
            "// using static Proptastic.Tests.Stateful.BankingStep;",
            (string)failed["rendered"]!,
            StringComparison.Ordinal);
    }

    [Fact]
    public void A_failures_event_has_its_fields_in_the_order_javas_has_them()
    {
        Assert.Throws<PropertyFailedException>(
            () => ForAll(Integers(), Integers()).Seed(1).Check((big, other) => Assert.True(big < int.MaxValue - 1)));
        var java = JsonNode.Parse(File.ReadAllText(PathOf("tests/Proptastic.Tests/Files/JavaEvent.json")))!.AsObject();
        Assert.Equal(java.Select(field => field.Key), Event().AsObject().Select(field => field.Key));
    }

    [Fact]
    public void A_passing_events_fields_are_in_javas_order()
    {
        ForAll(Integers()).Seed(1).Tries(5).Check(number => { });
        Assert.Equal(
            ["schema", "edition", "reason", "property", "run", "started", "tries", "discarded", "seed", "corpus", "profile", "statistics", "durationMs", "howSure"],
            Event().AsObject().Select(field => field.Key));
    }

    [Fact]
    public void A_failing_example_leaves_its_event_but_no_manifest_line()
    {
        Assert.Throws<PropertyFailedException>(() => ForAll(Integers()).Example(5).Check(number => Assert.NotEqual(5, number)));
        var failed = Event();
        Assert.Empty(SchemaOf("events").Problems(failed));
        Assert.Equal(1, (int)failed["example"]!);
        Assert.False(File.Exists(Path.Combine(Kept, "properties.json")));
    }

    [Fact]
    public void PROPTASTIC_EVENTS_false_writes_neither()
    {
        using (Settings.Within(new Dictionary<string, string> { ["PROPTASTIC_DIR"] = Kept, ["PROPTASTIC_EVENTS"] = "false" }))
        {
            ForAll(Integers()).Tries(1).Check(_ => { });
        }
        Assert.False(Directory.Exists(Path.Combine(Kept, "events")));
        Assert.False(File.Exists(Path.Combine(Kept, "properties.json")));
    }

    [Fact]
    public void A_closed_generic_class_is_spelled_in_the_manifest_as_its_id_is()
    {
        var asked = new Asked(
            "Keeps", _ => [], _ => { }, [], [], null, null, typeof(ToldTests).Assembly,
            new Identity(typeof(Generic<int>), "Keeps"));
        new Telling(asked, Keeping.For(asked)).Manifest(new Seed(0x5eed), "chain", 1, null);
        var manifest = Manifest();
        Assert.Empty(SchemaOf("manifest").Problems(manifest));
        var line = manifest["properties"]![0]!;
        Assert.Equal(
            ("Proptastic.Tests.Files.Generic`1[Int32]#Keeps", "Proptastic.Tests.Files.Generic`1[Int32]"),
            ((string)line["id"]!, (string)line["class"]!));
    }

    [Fact]
    public async Task Properties_checked_at_once_each_keep_their_line_in_order_of_id()
    {
        var folder = Kept;
        await Task.WhenAll(Enumerable.Range(0, 16).Select(place => Task.Run(() =>
        {
            using var same = Settings.Within(new Dictionary<string, string> { ["PROPTASTIC_DIR"] = folder });
            ForAll(Integers()).Tries(1).Check(_ => { }, $"Property_{place:00}");
        })));
        var ids = Manifest()["properties"]!.AsArray().Select(line => (string)line!["id"]!).ToList();
        Assert.Equal(Enumerable.Range(0, 16).Select(place => $"Proptastic.Tests.Files.ToldTests#Property_{place:00}"), ids);
    }

    [Fact]
    public void The_checker_finds_what_breaks_a_schema()
    {
        var broken = JsonNode.Parse("""{"schema":"proptastic.manifest/v1","edition":"cobol","properties":[{"id":1}]}""");
        var problems = SchemaOf("manifest").Problems(broken);
        Assert.Contains(problems, problem => problem.StartsWith("$.edition:", StringComparison.Ordinal));
        Assert.Contains(problems, problem => problem.StartsWith("$.properties[0]: has no class", StringComparison.Ordinal));
    }
}

/// <summary>A generic class a test may run in, as NUnit runs a generic fixture.</summary>
public sealed class Generic<T>;
