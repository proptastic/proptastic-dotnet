using System;
using System.Collections.Generic;
using System.IO;
using Proptastic.Choices;
using Proptastic.Files;
using Proptastic.Running;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Files;

/// <summary>A property's corpus: its entries run before any random try, and failing inputs added to it when asked.</summary>
public class CorpusRunTests
{
    private const string Test = "A_corpus_property";

    private static string Root => Settings.Said("PROPTASTIC_CORPUS")!;

    private static string Folder => Corpus.Folder(Root, $"{typeof(CorpusRunTests).FullName}#{Test}");

    private static IDisposable Also(string variable, string value) =>
        Settings.Within(new Dictionary<string, string>
        {
            ["PROPTASTIC_DIR"] = Settings.Said("PROPTASTIC_DIR")!,
            ["PROPTASTIC_CORPUS"] = Root,
            [variable] = value,
        });

    private static string Failure(Action property) => Assert.Throws<PropertyFailedException>(property).Report();

    private static Property<int> Numbers() => ForAll(Integers().AtLeast(0).AtMost(1000)).Seed(1);

    [Fact]
    public void An_entry_runs_before_any_random_try()
    {
        Corpus.Add(Folder, ChoiceSequence.Parse("700/1000"), "number = 700", Corpus.Fingerprint("Integers()[0,1000]"));
        var tried = new List<int>();
        var failure = Failure(() => Numbers().Check(
            number =>
            {
                tried.Add(number);
                Assert.True(number < 600);
            },
            Test));
        Assert.Equal(700, tried[0]);
        Assert.StartsWith($"{Test} failed after 1 try (seed 0x1)", failure, StringComparison.Ordinal);
        Assert.Contains("shrunk counterexample: number = 600", failure, StringComparison.Ordinal);
    }

    [Fact]
    public void With_no_tries_asked_for_every_entry_runs_and_nothing_more()
    {
        Corpus.Add(Folder, ChoiceSequence.Parse("7/1000"), "number = 7", "f");
        Corpus.Add(Folder, ChoiceSequence.Parse("3/1000"), "number = 3", "f");
        var tried = new List<int>();
        Numbers().Tries(0).Allow("nondeterministic", "counts its checks").Check(tried.Add, Test);
        Assert.Equal([3, 7], tried);
    }

    [Fact]
    public void The_folder_says_its_property_and_its_domains_shape()
    {
        Numbers().Tries(1).Check(_ => { }, Test);
        var description = File.ReadAllLines(Path.Combine(Folder, "property.txt"));
        Assert.Equal(
            [$"key={typeof(CorpusRunTests).FullName}#{Test}", $"domain={Corpus.Fingerprint("Integers()[0,1000]")}", "shape=Integers()[0,1000]"],
            description);
    }

    [Fact]
    public void A_failing_input_is_added_only_when_failing_inputs_are_recorded()
    {
        Failure(() => Numbers().Check(number => Assert.True(number < 600), Test));
        Assert.Empty(Corpus.Entries(Folder));
        using (Also("PROPTASTIC_REPLAY", "false"))
        using (Also("PROPTASTIC_CORPUS_RECORD", "true"))
        {
            Failure(() => Numbers().Check(number => Assert.True(number < 600), Test));
        }
        var entry = Assert.Single(Corpus.Entries(Folder));
        Assert.Equal(("600/1000", Corpus.Fingerprint("Integers()[0,1000]")), (entry.Choices.Text, entry.Domain));
        Assert.Contains("input=number = 600", File.ReadAllText(Path.Combine(Folder, entry.Hash + ".txt")), StringComparison.Ordinal);
    }

    [Fact]
    public void The_nightly_profile_records_failing_inputs_unless_PROPTASTIC_CORPUS_RECORD_says_not()
    {
        using (Also("PROPTASTIC_PROFILE", "nightly"))
        {
            Assert.True(Settings.Records());
        }
        using (Settings.Within(new Dictionary<string, string> { ["PROPTASTIC_PROFILE"] = "nightly", ["PROPTASTIC_CORPUS_RECORD"] = "false" }))
        {
            Assert.False(Settings.Records());
        }
        using (Also("PROPTASTIC_PROFILE", "local"))
        {
            Assert.False(Settings.Records());
        }
    }

    [Fact]
    public void PROPTASTIC_CORPUS_off_keeps_no_corpus()
    {
        using (Also("PROPTASTIC_CORPUS", "off"))
        {
            Numbers().Tries(1).Check(_ => { }, Test);
        }
        Assert.False(Directory.Exists(Root));
    }

    [Fact]
    public void A_domains_shape_is_its_factories_bounds_and_sizes()
    {
        Assert.Equal(
            "Lists(Integers()[0,9])[0,100],Strings()[1,5]+singleLine,Booleans().Map(…)",
            string.Join(',', new[]
            {
                Lists(Integers().AtLeast(0).AtMost(9)).Shape,
                Strings().OfLength(atLeast: 1, atMost: 5).SingleLine().Shape,
                Booleans().Map(flag => !flag).Shape,
            }));
    }
}
