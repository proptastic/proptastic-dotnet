using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Proptastic.Choices;
using Proptastic.Files;
using Proptastic.Running;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Files;

/// <summary><c>PROPTASTIC_CORPUS_REKEY</c>: stale entries that still decode the same are written again under the domains as they are now.</summary>
public class RekeyTests
{
    private const string Old = "0123456789abcdef";

    private static string Folder(string id) => Corpus.Folder(Settings.Said("PROPTASTIC_CORPUS")!, "id." + id);

    private static IDisposable Rekeying() => Settings.Within(new Dictionary<string, string> { ["PROPTASTIC_CORPUS_REKEY"] = "true" });

    [Fact]
    public void Stale_entries_that_still_decode_are_rekeyed()
    {
        var folder = Folder("rekey");
        Corpus.Add(folder, ChoiceSequence.Parse("3/9"), "x = 3", Old);
        Corpus.Add(folder, ChoiceSequence.Parse("3/19"), "x = 3", Old);
        Corpus.Add(folder, ChoiceSequence.Parse("7/9"), "x = 7", Old);
        Corpus.Add(folder, ChoiceSequence.Parse("3/9 1/1"), "x = 3", Old);
        using var said = Rekeying();
        var domain = Integers().AtLeast(0).AtMost(9).Filter(number => number != 7);
        var property = ForAll(domain).Id("rekey").Tries(0);
        property.Check(number => Assert.True(number < 10));
        var shape = File.ReadAllLines(Path.Combine(folder, "property.txt")).Single(line => line.StartsWith("shape=", StringComparison.Ordinal))[6..];
        var now = Corpus.Fingerprint(shape);
        var fresh = Corpus.Entries(folder).Where(entry => entry.Domain == now).ToList();
        Assert.Equal("3/9", Assert.Single(fresh).Choices.Text);
        Assert.EndsWith($"domain={now}\ninput=x = 3\n", File.ReadAllText(Path.Combine(folder, fresh[0].Hash + ".txt")), StringComparison.Ordinal);
    }

    [Fact]
    public void A_failing_property_is_rekeyed_first()
    {
        var folder = Folder("failing");
        Corpus.Add(folder, ChoiceSequence.Parse("3/9"), "x = 3", Old);
        using var said = Rekeying();
        Assert.Throws<PropertyFailedException>(
            () => ForAll(Integers().AtLeast(0).AtMost(9)).Id("failing").Example(1).Tries(0).Check(number => Assert.Fail("no")));
        Assert.NotEqual(Old, Assert.Single(Corpus.Entries(folder)).Domain);
    }

    [Fact]
    public void Stale_entries_stay_stale_unless_rekeying_is_on()
    {
        var folder = Folder("left");
        Corpus.Add(folder, ChoiceSequence.Parse("3/9"), "x = 3", Old);
        ForAll(Integers().AtLeast(0).AtMost(9)).Id("left").Tries(0).Check(number => Assert.True(number < 10));
        Assert.Equal(Old, Assert.Single(Corpus.Entries(folder)).Domain);
    }
}
