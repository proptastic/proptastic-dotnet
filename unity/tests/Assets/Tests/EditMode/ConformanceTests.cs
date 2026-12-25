using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Proptastic.Json;
using UnityEngine;
using static Proptastic.Properties;

namespace Proptastic.Tests
{
    /// <summary>
    /// The contract's conformance scenarios in Unity's editor: each as a property under NUnit, its
    /// report masked as the contract masks it, printing what every edition prints.
    /// </summary>
    public class ConformanceTests
    {
        private static readonly Dictionary<string, Action> Scenarios = new Dictionary<string, Action>
        {
            ["C1"] = () => ForAll(Lists(Integers())).Seed(1).Check(xs => Assert.That(xs.Distinct().Count(), Is.EqualTo(xs.Count))),
            ["C2"] = () => ForAll(Integers()).Seed(1).Check(number => Assert.That(number < 100)),
            ["C3"] = () => ForAll(Strings()).Seed(1).Check(text => Assert.That(text.Length < 3)),
            ["C4"] = () => ForAll(Booleans()).Seed(1).Check(flag => Assert.That(flag, Is.False)),
            ["C5"] = () => ForAll(Integers()).Example(5).Seed(1).Check(number => Assert.That(number, Is.Not.EqualTo(5))),
            ["C6"] = () => ForAll(Lists(Integers())).Seed(1).Check(xs => Assert.That(xs.Aggregate(0, (sum, x) => unchecked(sum + x)) < 100)),
            ["C7"] = () => ForAll(Doubles()).Seed(1).Check(number => Assert.That(double.IsInfinity(number), Is.False)),
            ["C8"] = () => ForAll(Lists(Doubles()))
                .Example(new List<double> { 1.0E-5, 1.0E-4, 0.001, 9999999.0, 1.0E7, 0.30000000000000004 })
                .Seed(1)
                .Check(numbers => Assert.That(numbers, Is.Empty)),
            ["C9"] = () => ForAll(Lists(Floats()))
                .Example(new List<float> { 2.4414062E-4f, 1.0E-5f, 1.4E-45f, 1.6777216E7f })
                .Seed(1)
                .Check(numbers => Assert.That(numbers, Is.Empty)),
            ["C10"] = () => ForAll(Lists(Integers().AtLeast(0).AtMost(100)).OfSize(5))
                .Seed(1)
                .Check(waits => Assert.That(waits.Sum() < 9)),
            ["C11"] = () => ForAll(AddingPositives())
                .Example(Step("add", 0), Step("add", 1), Step("add", 1))
                .Seed(1)
                .Check(),
            ["C12"] = () => ForAll(Lists(Domain(Integers().AtLeast(0).AtMost(5), Integers().AtLeast(0).AtMost(5), (major, minor) => $"{major}.{minor}")))
                .Seed(1)
                .Check(versions =>
                {
                    foreach (var version in versions)
                    {
                        Assert.That(version.StartsWith("0", System.StringComparison.Ordinal));
                    }
                }),
        };

        private static readonly Regex Facts = new Regex("^ *(?<key>rerun|failed at|saved): .*$");
        private static readonly Regex Test = new Regex("^(?<test>\\S+) failed ");
        private static readonly Regex Tries = new Regex(" failed after (?<tries>1 try|[\\d,]+ tries) ");
        private static readonly Regex SeedIn = new Regex("\\(seed (?<seed>0x[0-9a-f]+)\\)");
        private static readonly Regex DrawNames = new Regex("(?<before>counterexample: |, )(?<name>[a-z][A-Za-z0-9_]*) = ");
        private static readonly Regex Stacked = new Regex("^(?<indent> *)(?<key>pin it|rerun|failed at|saved):$");
        private static readonly Regex Pin = new Regex("^(?<key> *pin it: ).*$");

        private sealed class Counter
        {
            public int Value { get; set; }
        }

        private static Steps<Counter> AddingPositives() =>
            Steps(() => new Counter())
                .Step("add", Integers(), (counter, amount) =>
                {
                    Assume(amount > 0);
                    counter.Value += amount;
                })
                .Invariant("stays below 2", counter => counter.Value < 2);

        private static IEnumerable<JsonNode> Contracts()
        {
            var contract = JsonNode.Parse(File.ReadAllText(Shared.File("v1.json")))!;
            return (JsonArray)contract["conformance"]!["scenarios"]!;
        }

        [Test]
        public void Each_scenario_is_a_property()
        {
            Assert.That(Contracts().Select(scenario => (string)scenario["id"]!).OrderBy(id => id), Is.EqualTo(Scenarios.Keys.OrderBy(id => id)));
        }

        [Test]
        public void Each_scenario_reports_what_the_contract_says()
        {
            foreach (var scenario in Contracts())
            {
                var id = (string)scenario["id"]!;
                var folder = Path.Combine(Path.GetTempPath(), "proptastic-conformance-" + Guid.NewGuid().ToString("N"));
                Environment.SetEnvironmentVariable("PROPTASTIC_DIR", folder);
                try
                {
                    var failure = Assert.Throws<PropertyFailedException>(() => Scenarios[id]());
                    var expected = ((JsonArray)scenario["report"]!).Select(line => (string)line!);
                    Assert.That(Masked(Report(failure.Message)), Is.EqualTo(expected), id);
                }
                finally
                {
                    Environment.SetEnvironmentVariable("PROPTASTIC_DIR", null);
                    if (Directory.Exists(folder))
                    {
                        Directory.Delete(folder, true);
                    }
                }
            }
        }

        /// <summary>The report after what leads it, a blank line between: the source line, or a stateful run's lead.</summary>
        private static string Report(string message)
        {
            var lead = message.IndexOf("\n\n", StringComparison.Ordinal);
            var header = Test.Match(message.Substring(lead + 2));
            return lead >= 0 && header.Success ? message.Substring(lead + 2) : message;
        }

        private static List<string> Masked(string report) =>
            Unstacked(report).Where(line => !Facts.IsMatch(line)).Select(MaskedLine).ToList();

        private static List<string> Unstacked(string report)
        {
            var lines = new List<string>();
            var stackedAt = -1;
            foreach (var line in report.Split('\n'))
            {
                if (stackedAt >= 0 && line.Length - line.TrimStart(' ').Length > stackedAt)
                {
                    lines[lines.Count - 1] += " " + line.Trim();
                    continue;
                }
                var stacked = Stacked.Match(line);
                stackedAt = stacked.Success ? stacked.Groups["indent"].Length : -1;
                lines.Add(line);
            }
            return lines;
        }

        private static string MaskedLine(string line)
        {
            var header = Tries.Replace(Test.Replace(line, "<test> failed ", 1), " failed after <tries> ", 1);
            var unnamed = DrawNames.Replace(SeedIn.Replace(header, "(seed <seed>)", 1), match => match.Groups["before"].Value);
            return Pin.Replace(unnamed, match => match.Groups["key"].Value + "<pin>", 1);
        }
    }
}
