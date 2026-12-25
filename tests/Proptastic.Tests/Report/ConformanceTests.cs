using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Proptastic.Tests.Isolation;
using Xunit;
using static Proptastic.Properties;
using static Proptastic.Tests.Contract.Contract;

namespace Proptastic.Tests.Report;

/// <summary>
/// The contract's conformance scenarios: each as a C# property, its failure masked as the contract
/// masks it, printing what every edition prints.
/// </summary>
public partial class ConformanceTests
{
    private static readonly string[] Masks = ["test", "tries", "seed", "names", "pin", "facts"];

    private static readonly Dictionary<string, Action> Scenarios = new()
    {
        ["C1"] = () => ForAll(Lists(Integers())).Seed(1).Check(xs => Assert.Equal(xs.Count, xs.Distinct().Count())),
        ["C2"] = () => ForAll(Integers()).Seed(1).Check(number => Assert.True(number < 100)),
        ["C3"] = () => ForAll(Strings()).Seed(1).Check(text => Assert.True(text.Length < 3)),
        ["C4"] = () => ForAll(Booleans()).Seed(1).Check(flag => Assert.False(flag)),
        ["C5"] = () => ForAll(Integers()).Example(5).Seed(1).Check(number => Assert.NotEqual(5, number)),
        ["C6"] = () => ForAll(Lists(Integers())).Seed(1).Check(xs => Assert.True(xs.Aggregate(0, (sum, x) => unchecked(sum + x)) < 100)),
        ["C7"] = () => ForAll(Doubles()).Seed(1).Check(number => Assert.False(double.IsInfinity(number))),
        ["C8"] = () => ForAll(Lists(Doubles()))
            .Example([1.0E-5, 1.0E-4, 0.001, 9999999.0, 1.0E7, 0.30000000000000004])
            .Seed(1)
            .Check(numbers => Assert.Empty(numbers)),
        ["C9"] = () => ForAll(Lists(Floats()))
            .Example([2.4414062E-4f, 1.0E-5f, 1.4E-45f, 1.6777216E7f])
            .Seed(1)
            .Check(numbers => Assert.Empty(numbers)),
        ["C10"] = () => ForAll(Lists(Integers().AtLeast(0).AtMost(100)).OfSize(5))
            .Seed(1)
            .Check(waits => Assert.True(waits.Sum() < 9)),
        ["C11"] = () => ForAll(AddingPositives())
            .Example(Step("add", 0), Step("add", 1), Step("add", 1))
            .Seed(1)
            .Check(),
        ["C12"] = () => ForAll(Lists(Domain(Integers().AtLeast(0).AtMost(5), Integers().AtLeast(0).AtMost(5), (major, minor) => $"{major}.{minor}")))
            .Seed(1)
            .Check(versions => Assert.All(versions, version => Assert.StartsWith("0", version, StringComparison.Ordinal))),
    };

    /// <summary>A counter, the state of scenario C11's steps, with no text of its own.</summary>
    private sealed class Counter
    {
        public int Value { get; set; }
    }

    /// <summary>Scenario C11's steps: <c>add</c> skips itself, by <c>Assume</c>, unless its integer is positive.</summary>
    private static Steps<Counter> AddingPositives() =>
        Steps(() => new Counter())
            .Step("add", Integers(), (counter, amount) =>
            {
                Assume(amount > 0);
                counter.Value += amount;
            })
            .Invariant("stays below 2", counter => counter.Value < 2);

    /// <summary>The scenarios the C# edition doesn't run yet: none.</summary>
    private static readonly string[] NotYet = [];

    [Fact]
    public void The_masks_are_the_contracts()
    {
        Assert.Equal(Masks, Section("conformance", "masks").AsArray().Select(mask => (string)mask!["mask"]!));
    }

    [Fact]
    public void Each_scenario_is_a_csharp_property_or_said_not_yet()
    {
        var ids = Section("conformance", "scenarios").AsArray().Select(scenario => (string)scenario!["id"]!);
        Assert.Equal(ids.Order(), Scenarios.Keys.Concat(NotYet).Order());
    }

    /// <summary>
    /// Unity's copy of the scenarios, which only Unity runs (unity/tests), names every scenario the
    /// contract has: a new one fails here, in CI, rather than in Unity, which CI doesn't run.
    /// </summary>
    [Fact]
    public void Unitys_scenarios_are_the_contracts()
    {
        var ids = Section("conformance", "scenarios").AsArray().Select(scenario => (string)scenario!["id"]!);
        var unitys = UnityScenario().Matches(System.IO.File.ReadAllText(PathOf("unity/tests/Assets/Tests/EditMode/ConformanceTests.cs")))
            .Select(match => match.Groups["id"].Value);
        Assert.Equal(ids.Order(), unitys.Order());
    }

    /// <summary>A scenario's entry in Unity's dictionary of them, <c>["C12"] = () =&gt;</c>.</summary>
    [GeneratedRegex(@"\[""(?<id>C[0-9]+)""\] = \(\) =>")]
    private static partial Regex UnityScenario();

    [Fact]
    public void Each_scenario_reports_what_the_contract_says()
    {
        foreach (var scenario in Section("conformance", "scenarios").AsArray())
        {
            var id = (string)scenario!["id"]!;
            if (Scenarios.TryGetValue(id, out var property))
            {
                // Every scenario is a property of this one test, so each has folders of its own,
                // or one would replay the counterexample the one before saved.
                using var own = OwnFoldersAttribute.Fresh();
                var failure = Assert.Throws<PropertyFailedException>(property);
                var expected = scenario["report"]!.AsArray().Select(line => (string)line!);
                Assert.Equal((id, string.Join('\n', expected)), (id, string.Join('\n', Masked(failure.Report()))));
            }
        }
    }

    [Fact]
    public void The_masks_leave_what_every_edition_shares()
    {
        var report = """
            Sorting_keeps_size failed after 1,024 tries (seed 0x5eed)
              shrunk counterexample: xs = [0, 0], limit = 3
                             pin it: .Example([0, 0], 3)
                          failed at: SortTests.cs:4
                              rerun: PROPTASTIC_SEED=0x5eed dotnet test
            """;
        Assert.Equal(
            ["<test> failed after <tries> (seed <seed>)", "  shrunk counterexample: [0, 0], 3", "                 pin it: <pin>"],
            Masked(report));
    }

    [Fact]
    public void The_masks_take_a_stacked_fact_with_the_lines_under_it()
    {
        var report = """
            Adds_up failed on example 1 of 1
              steps:
                1. add(1)
                2. add(1)
              pin it:
                .Example(Step("add", 1), Step("add", 1))
                // typed pins come from [StepBuilder]
              failed at:
                ConformanceTests.cs:133
              saved:
                proptastic/events/e.json
            """;
        Assert.Equal(
            ["<test> failed on example 1 of 1", "  steps:", "    1. add(1)", "    2. add(1)", "  pin it: <pin>"],
            Masked(report));
    }

    private static List<string> Masked(string report) =>
        [.. Unstacked(report).Where(line => !Facts().IsMatch(line)).Select(MaskedLine)];

    /// <summary>
    /// The report's lines, each stacked fact's value, the lines indented under its key, put on the
    /// key's line, as a fact that fits is printed: so the masks see a fact one way, stacked or not.
    /// </summary>
    private static List<string> Unstacked(string report)
    {
        var lines = new List<string>();
        var stackedAt = -1;
        foreach (var line in report.Split('\n'))
        {
            if (stackedAt >= 0 && IndentOf(line) > stackedAt)
            {
                lines[^1] += " " + line.Trim();
                continue;
            }
            var stacked = Stacked().Match(line);
            stackedAt = stacked.Success ? stacked.Groups["indent"].Length : -1;
            lines.Add(line);
        }
        return lines;
    }

    private static int IndentOf(string line) => line.Length - line.TrimStart(' ').Length;

    private static string MaskedLine(string line)
    {
        var header = Tries().Replace(Test().Replace(line, "<test> failed ", 1), " failed after <tries> ", 1);
        var unnamed = DrawNames().Replace(SeedIn().Replace(header, "(seed <seed>)", 1), match => match.Groups["before"].Value);
        return Pin().Replace(unnamed, match => match.Groups["key"].Value + "<pin>", 1);
    }

    [GeneratedRegex("^ *(?<key>rerun|failed at|saved): .*$")]
    private static partial Regex Facts();

    [GeneratedRegex("^(?<test>\\S+) failed ")]
    private static partial Regex Test();

    [GeneratedRegex(" failed after (?<tries>1 try|[\\d,]+ tries) ")]
    private static partial Regex Tries();

    [GeneratedRegex("\\(seed (?<seed>0x[0-9a-f]+)\\)")]
    private static partial Regex SeedIn();

    [GeneratedRegex("(?<before>counterexample: |, )(?<name>[a-z][A-Za-z0-9_]*) = ")]
    private static partial Regex DrawNames();

    [GeneratedRegex("^(?<indent> *)(?<key>pin it|rerun|failed at|saved):$")]
    private static partial Regex Stacked();

    [GeneratedRegex("^(?<key> *pin it: ).*$")]
    private static partial Regex Pin();
}
