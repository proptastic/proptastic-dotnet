using System;
using System.IO;
using System.Linq;
using Proptastic.Choices;
using Proptastic.Files;
using Xunit;
using static Proptastic.Tests.Contract.Contract;

namespace Proptastic.Tests.Files;

/// <summary>A saved counterexample's file and its id, held to the contract (decisions 52 and 67).</summary>
public class CounterexamplesTests
{
    private const string Property = "Bank.AccountTests#Keeps_the_total";

    [Fact]
    public void Each_golden_counterexample_has_the_contracts_id()
    {
        var golden = Section("counterexamples", "ids", "golden").AsArray()
            .Select(entry => ((string)entry!["property"]!, (string)entry["choices"]!, (string)entry["id"]!)).ToList();
        Assert.NotEmpty(golden);
        Assert.Equal(golden, golden.Select(entry => (entry.Item1, entry.Item2, Counterexamples.Id(entry.Item1, entry.Item2))));
    }

    [Fact]
    public void A_file_with_no_id_takes_the_golden_id_of_its_choices_as_written()
    {
        foreach (var entry in Section("counterexamples", "ids", "golden").AsArray())
        {
            var saved = Counterexamples.Parse($"seed=1\nchoices={(string)entry!["choices"]!}\n", (string)entry["property"]!);
            Assert.Equal((string)entry["id"]!, saved?.Id);
        }
    }

    [Fact]
    public void The_file_is_its_id_its_seed_signed_and_its_choices_each_ended_by_a_line_feed()
    {
        var choices = ChoiceSequence.Parse("1/1 0/4294967295 0/1");
        Assert.Equal(
            "id=ca87c5637\nseed=-1\nchoices=1/1 0/4294967295 0/1\n",
            Counterexamples.Text("ca87c5637", new Seed(ulong.MaxValue), choices));
    }

    [Fact]
    public void A_counterexample_in_a_region_zone_has_its_tzdb_after_its_choices_and_is_read_with_it()
    {
        var choices = ChoiceSequence.Parse("1/1");
        var text = Counterexamples.Text("cd0f159a6", new Seed(5), choices, "2026f");
        Assert.Equal("id=cd0f159a6\nseed=5\nchoices=1/1\ntzdb=2026f\n", text);
        Assert.Equal("2026f", Counterexamples.Parse(text, Property)?.Tzdb);
        Assert.Null(Counterexamples.Parse("seed=1\nchoices=0/1\n", Property)?.Tzdb);
    }

    [Fact]
    public void A_file_is_read_with_carriage_returns_and_lines_it_doesnt_know()
    {
        var saved = Counterexamples.Parse("id=cd0f159a6\r\nseed=-1\r\nlater=yes\r\nchoices=199/4294967295\r\n", Property);
        Assert.Equal(new Saved("cd0f159a6", new Seed(ulong.MaxValue), ChoiceSequence.Parse("199/4294967295")), saved);
    }

    [Theory]
    [InlineData("id=C0F159A6\nseed=1\nchoices=0/1\n")]
    [InlineData("id=cd0f159a\nseed=1\nchoices=0/1\n")]
    [InlineData("id=cd0f159a6\nseed=1\nchoices=01/1\n")]
    [InlineData("id=cd0f159a6\nseed=1\nchoices=0/1\nformat=2\n")]
    [InlineData("id=cd0f159a6\nseed=+1\nchoices=0/1\n")]
    [InlineData("id=cd0f159a6\nchoices=0/1\n")]
    [InlineData("id=cd0f159a6\nseed=1\n")]
    public void A_file_that_breaks_the_form_counts_as_none_saved(string text)
    {
        Assert.Null(Counterexamples.Parse(text, Property));
    }

    [Fact]
    public void Saving_the_same_choices_again_keeps_the_id_and_other_choices_take_their_own()
    {
        var folder = Directory.CreateTempSubdirectory("proptastic-test").FullName;
        try
        {
            File.WriteAllText(Counterexamples.File(folder, Property).Also(Directory.CreateDirectory), "id=c00000001\nseed=5\nchoices=3/9\n");
            Assert.Equal("c00000001", Counterexamples.Save(folder, Property, (new Seed(6), ChoiceSequence.Parse("3/10"))));
            var other = ChoiceSequence.Parse("4/10");
            Assert.Equal(Counterexamples.Id(Property, other.Text), Counterexamples.Save(folder, Property, (new Seed(6), other)));
            Counterexamples.Delete(folder, Property);
            Assert.Null(Counterexamples.Read(folder, Property));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}

internal static class Making
{
    /// <summary>Makes <paramref name="file"/>'s folder with <paramref name="make"/>, and gives the file back.</summary>
    internal static string Also(this string file, Func<string, DirectoryInfo> make)
    {
        make(Path.GetDirectoryName(file)!);
        return file;
    }
}
