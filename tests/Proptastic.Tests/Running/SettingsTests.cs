using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Proptastic.Choices;
using Proptastic.Files;
using Proptastic.Running;
using Xunit;
using static Proptastic.Properties;
using static Proptastic.Tests.Contract.Contract;

namespace Proptastic.Tests.Running;

/// <summary>The settings, each read through one table the contract's <c>settings</c> holds it to, and what each does to a run.</summary>
public class SettingsTests
{
    private const string Test = "A_set_property";

    private static string Kept => Settings.Said("PROPTASTIC_DIR")!;

    private static string Root => Settings.Said("PROPTASTIC_CORPUS")!;

    /// <summary>What follows, under the test's own folders and <paramref name="said"/>.</summary>
    private static IDisposable With(params (string Variable, string Value)[] said)
    {
        var settings = new Dictionary<string, string> { ["PROPTASTIC_DIR"] = Kept, ["PROPTASTIC_CORPUS"] = Root };
        foreach (var (variable, value) in said)
        {
            settings[variable] = value;
        }
        return Settings.Within(settings);
    }

    private static JsonNode Event() =>
        JsonNode.Parse(File.ReadAllText(Assert.Single(Directory.GetFiles(Path.Combine(Kept, "events")))))!;

    private static JsonNode ManifestLine() =>
        JsonNode.Parse(File.ReadAllText(Path.Combine(Kept, "properties.json")))!["properties"]![0]!;

    /// <summary>How many times a property over 0 to 1,000 seeded 1, asking <paramref name="tries"/>, ran its check.</summary>
    private static int Ran(int? tries = null)
    {
        var ran = 0;
        var property = ForAll(Integers().AtLeast(0).AtMost(1000)).Seed(1);
        (tries is { } asked ? property.Tries(asked) : property).Allow("nondeterministic", "counts its checks").Check(number => ran++, Test);
        return ran;
    }

    private static void Plant(params string[] entries)
    {
        var folder = Corpus.Folder(Root, $"{typeof(SettingsTests).FullName}#{Test}");
        foreach (var entry in entries)
        {
            Corpus.Add(folder, ChoiceSequence.Parse(entry), entry, Corpus.Fingerprint("Integers()[0,1000]"));
        }
    }

    [Fact]
    public void The_table_holds_every_setting_the_contract_lists_in_its_order()
    {
        var listed = Section("settings", "variables").AsArray().Select(setting => (string)setting!["variable"]!);
        Assert.Equal(listed, Setting.All.Select(setting => setting.Variable));
    }

    [Fact]
    public void A_value_a_setting_does_not_take_is_refused_as_the_property_starts()
    {
        using var said = With(("PROPTASTIC_NUMBERS", "hex"));
        var refused = Assert.Throws<ArgumentException>(() => Ran());
        Assert.Equal(
            "proptastic: PROPTASTIC_NUMBERS is hex, and takes named or decimal: "
            + "how a failure writes a whole number at its type's bound or near a power of two",
            refused.Message);
    }

    [Theory]
    [InlineData("PROPTASTIC_TRIES", "-1")]
    [InlineData("PROPTASTIC_PROFILE", "Nightly")]
    [InlineData("PROPTASTIC_BUDGET", "2 seconds")]
    [InlineData("PROPTASTIC_CERTAINTY", "0.5")]
    [InlineData("PROPTASTIC_COLOR", "yes")]
    [InlineData("PROPTASTIC_CORPUS_RECORD", "1")]
    public void Each_checked_setting_says_what_it_was_and_what_it_takes(string variable, string value)
    {
        using var said = With((variable, value));
        var refused = Assert.Throws<ArgumentException>(() => Ran());
        Assert.StartsWith($"proptastic: {variable} is {value}, and takes ", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void PROPTASTIC_SHRINK_false_reports_the_input_found_as_its_counterexample()
    {
        using var said = With(("PROPTASTIC_SHRINK", "false"));
        var failure = Assert.Throws<PropertyFailedException>(
            () => ForAll(Integers()).Seed(1).Check(number => Assert.True(number < 100), Test)).Message;
        Assert.Contains("\n  counterexample: number = ", failure, StringComparison.Ordinal);
        Assert.DoesNotContain("shrunk", failure, StringComparison.Ordinal);
        Assert.DoesNotContain("number = 100\n", failure, StringComparison.Ordinal);
        Assert.Equal((false, 0), ((bool)Event()["shrunk"]!, (int)Event()["shrinkSteps"]!));
    }

    [Fact]
    public void The_nightly_profile_makes_ten_times_the_chains_tries()
    {
        using var said = With(("PROPTASTIC_PROFILE", "nightly"));
        Assert.Equal(300, Ran(30));
        Assert.Equal(("nightly", 300), ((string)ManifestLine()["profile"]!, (int)ManifestLine()["tries"]!));
    }

    [Fact]
    public void PROPTASTIC_TRIES_wins_over_the_profile_and_the_chain()
    {
        using var said = With(("PROPTASTIC_PROFILE", "nightly"), ("PROPTASTIC_TRIES", "7"));
        Assert.Equal(7, Ran(30));
    }

    [Fact]
    public void The_local_profile_counts_corpus_entries_among_its_tries()
    {
        Plant("1/1000", "2/1000", "3/1000");
        Assert.Equal(5, Ran(5));
        Assert.Equal((5, 3), ((int)Event()["tries"]!, (int)Event()["corpus"]!));
    }

    [Fact]
    public void The_pr_profile_runs_every_entry_then_the_chains_tries()
    {
        Plant("1/1000", "2/1000", "3/1000");
        using var said = With(("PROPTASTIC_PROFILE", "pr"));
        Assert.Equal(8, Ran(5));
        Assert.Equal(("pr", 3), ((string)Event()["profile"]!, (int)Event()["corpus"]!));
    }

    [Fact]
    public void No_tries_runs_the_corpus_alone()
    {
        Plant("1/1000", "2/1000");
        using var said = With(("PROPTASTIC_TRIES", "0"));
        Assert.Equal(2, Ran(50));
    }

    /// <summary>Spends <paramref name="milliseconds"/> of the wall clock, so a budget shorter than it has run out.</summary>
    private static void Spend(int milliseconds)
    {
        var clock = Stopwatch.StartNew();
        while (clock.ElapsedMilliseconds < milliseconds)
        {
        }
    }

    [Fact]
    public void A_check_that_always_fails_fails_under_a_spent_budget()
    {
        using var said = With(("PROPTASTIC_BUDGET", "1ms"));
        Assert.Throws<PropertyFailedException>(() => ForAll(Integers()).Seed(1).Check(
            number =>
            {
                Spend(2);
                Assert.Fail("always");
            },
            Test));
    }

    [Fact]
    public void A_discarded_first_try_is_not_the_one_that_is_left()
    {
        using var said = With(("PROPTASTIC_BUDGET", "1ms"));
        var calls = 0;
        var ran = 0;
        ForAll(Integers()).Seed(1).Tries(1000).Check(
            number =>
            {
                calls++;
                Spend(2);
                Assume(calls > 3);
                ran++;
            },
            Test);
        Assert.Equal((4, 1), (calls, ran));
        Assert.Equal(("1ms", 1, 3), ((string)Event()["budget"]!, (int)Event()["tries"]!, (int)Event()["discarded"]!));
    }

    [Fact]
    public void A_budget_that_runs_out_ends_the_tries_and_is_told()
    {
        using var said = With(("PROPTASTIC_BUDGET", "1ms"));
        var ran = 0;
        ForAll(Integers()).Seed(1).Tries(1000).Check(
            number =>
            {
                ran++;
                var clock = Stopwatch.StartNew();
                while (clock.ElapsedMilliseconds < 2)
                {
                }
            },
            Test);
        Assert.Equal(1, ran);
        Assert.Equal(("1ms", 1), ((string)Event()["budget"]!, (int)Event()["tries"]!));
        Assert.Equal("1ms", (string)ManifestLine()["budget"]!);
    }

    [Fact]
    public void A_run_whose_tries_end_first_has_no_budget_in_its_event()
    {
        using var said = With(("PROPTASTIC_BUDGET", "1h"));
        Assert.Equal(10, Ran(10));
        Assert.Null(Event()["budget"]);
        Assert.Equal("3600s", (string)ManifestLine()["budget"]!);
    }

    [Theory]
    [InlineData("500ms", 500)]
    [InlineData("2s", 2_000)]
    [InlineData("1m", 60_000)]
    [InlineData("1h", 3_600_000)]
    [InlineData("PT2S", 2_000)]
    [InlineData("PT1M30S", 90_000)]
    public void A_budget_is_a_duration_as_every_edition_takes_it(string said, long milliseconds)
    {
        Assert.Equal(TimeSpan.FromMilliseconds(milliseconds), Proptastic.Running.Durations.Read(said));
    }

    [Theory]
    [InlineData("2")]
    [InlineData("s")]
    [InlineData("-1s")]
    [InlineData("2 s")]
    [InlineData("P")]
    public void Anything_else_is_no_duration(string said)
    {
        Assert.Null(Proptastic.Running.Durations.Read(said));
    }

    [Fact]
    public void A_budget_is_said_back_in_seconds_where_it_is_whole_else_milliseconds()
    {
        Assert.Equal(("2s", "500ms", "90s"), (Proptastic.Running.Durations.Said(TimeSpan.FromSeconds(2)), Proptastic.Running.Durations.Said(TimeSpan.FromMilliseconds(500)), Proptastic.Running.Durations.Said(TimeSpan.FromSeconds(90))));
    }

    [Fact]
    public void A_rerun_line_keeps_the_tries_and_the_profile_that_shaped_the_run()
    {
        var sorting = new Identity(typeof(SettingsTests), "Sorting");
        using var said = With(("PROPTASTIC_TRIES", "500"), ("PROPTASTIC_PROFILE", "pr"), ("PROPTASTIC_BUDGET", "2s"));
        Assert.Equal(
            "PROPTASTIC_SEED=0x5eed PROPTASTIC_TRIES=500 PROPTASTIC_PROFILE=pr dotnet test --filter-method 'Proptastic.Tests.Running.SettingsTests.Sorting'",
            Rerun.Line(sorting, new Seed(0x5eed), Host.XunitOnTestingPlatform));
        using var cli = With(("PROPTASTIC_TRIES", "500"), ("PROPTASTIC_PROFILE", "pr"), ("PROPTASTIC_COMMANDS", "proptastic"));
        Assert.Equal(
            "proptastic run --only='Proptastic.Tests.Running.SettingsTests#Sorting' --seed=0x5eed --tries=500 --profile=pr",
            Rerun.Line(sorting, new Seed(0x5eed), Host.XunitOnTestingPlatform));
    }
}
