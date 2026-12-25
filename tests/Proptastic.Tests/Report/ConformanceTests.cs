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
    };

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

    private static List<string> Masked(string report) =>
        [.. report.Split('\n').Where(line => !Facts().IsMatch(line)).Select(MaskedLine)];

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

    [GeneratedRegex("^(?<key> *pin it: ).*$")]
    private static partial Regex Pin();
}
