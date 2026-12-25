using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json.Nodes;
using Proptastic.Choices;
using Proptastic.Files;
using Proptastic.Running;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Files;

/// <summary>A property's <c>Id</c>: the key of its corpus, so renaming or moving its test keeps its entries.</summary>
public class IdTests
{
    private static string Root => Settings.Said("PROPTASTIC_CORPUS")!;

    private static string Kept => Settings.Said("PROPTASTIC_DIR")!;

    [Fact]
    public void An_id_keys_the_corpus_whatever_the_test_is_called()
    {
        Corpus.Add(Corpus.Folder(Root, "id.numbers"), ChoiceSequence.Parse("700/1000"), "number = 700", Corpus.Fingerprint("Integers()[0,1000]"));
        var tried = new List<int>();
        ForAll(Integers().AtLeast(0).AtMost(1000)).Id("numbers").Seed(1).Tries(3).Check(tried.Add, "Renamed");
        Assert.Equal(700, tried[0]);
        var line = JsonNode.Parse(File.ReadAllText(Path.Combine(Kept, "properties.json")))!["properties"]![0]!;
        Assert.Equal(("id.numbers", "Proptastic.Tests.Files.IdTests#Renamed"), ((string)line["key"]!, (string)line["id"]!));
    }

    [Fact]
    public void Without_an_id_the_corpus_is_keyed_on_the_test()
    {
        Corpus.Add(Corpus.Folder(Root, "id.numbers"), ChoiceSequence.Parse("700/1000"), "number = 700", Corpus.Fingerprint("Integers()[0,1000]"));
        var tried = new List<int>();
        ForAll(Integers().AtLeast(0).AtMost(1000)).Seed(1).Tries(3).Check(tried.Add, "Renamed");
        Assert.DoesNotContain(700, tried);
    }

    [Fact]
    public void A_two_draw_property_takes_an_id_too()
    {
        var failure = Assert.Throws<PropertyFailedException>(
            () => ForAll(Integers(), Integers()).Id("pairs").Seed(1).Check((one, two) => Assert.True(one < 100), "Pairs"));
        Assert.StartsWith("Pairs failed after ", failure.Report(), StringComparison.Ordinal);
        var line = JsonNode.Parse(File.ReadAllText(Path.Combine(Kept, "properties.json")))!["properties"]![0]!;
        Assert.Equal("id.pairs", (string)line["key"]!);
    }

    [Fact]
    public void Every_arity_takes_an_id_through_its_chain()
    {
        ForAll(Integers(), Integers(), Integers(), Integers(), Integers(), Integers()).Id("sixes").Tries(1).Check((a, b, c, d, e, f) => { }, "Sixes");
        var line = JsonNode.Parse(File.ReadAllText(Path.Combine(Kept, "properties.json")))!["properties"]![0]!;
        Assert.Equal("id.sixes", (string)line["key"]!);
    }

    [Theory]
    [InlineData("")]
    [InlineData("a b")]
    [InlineData("a/b")]
    [InlineData("é")]
    public void An_id_is_letters_digits_dots_underscores_and_dashes(string id)
    {
        var refused = Assert.Throws<ArgumentException>(() => ForAll(Integers()).Id(id));
        Assert.StartsWith("an id is letters, digits, '.', '_' and '-', as a folder's name is: ", refused.Message, StringComparison.Ordinal);
    }
}
