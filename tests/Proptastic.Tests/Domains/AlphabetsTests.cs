using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Xunit;
using static Proptastic.Properties;
using static Proptastic.Tests.Contract.Contract;

namespace Proptastic.Tests.Domains;

/// <summary>Decision 96: the contract's named alphabets, each a constant on <c>Properties</c>, PascalCase as C# names constants.</summary>
public class AlphabetsTests
{
    private static string PascalCase(string upperSnake) =>
        string.Concat(upperSnake.Split('_').Select(word => word[..1] + word[1..].ToLowerInvariant()));

    [Fact]
    public void Each_alphabet_the_contract_names_is_a_constant_of_the_same_characters()
    {
        var alphabets = Section("strings", "alphabets").AsObject();
        Assert.NotEmpty(alphabets);
        var constants = typeof(Properties).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.IsLiteral && field.FieldType == typeof(string))
            .ToDictionary(field => field.Name, field => (string)field.GetRawConstantValue()!);
        var expected = alphabets.ToDictionary(entry => PascalCase(entry.Key), entry => (string)entry.Value!);
        Assert.Equal(expected.OrderBy(entry => entry.Key, StringComparer.Ordinal), constants.OrderBy(entry => entry.Key, StringComparer.Ordinal));
    }

    [Fact]
    public void A_string_drawn_from_them_holds_only_their_characters()
    {
        var seen = new HashSet<char>();
        ForAll(Strings().From(Letters, Digits)).Seed(0x5eed).Tries(200).Check(text => seen.UnionWith(text));
        Assert.Subset(Alphanumeric.ToHashSet(), seen);
    }

    [Fact]
    public void A_counterexample_shrinks_to_an_alphabets_first_character()
    {
        var failure = Assert.Throws<PropertyFailedException>(() =>
            ForAll(Strings().From(Uppercase).NonEmpty()).Seed(1).Check(text => Assert.Empty(text))).Message;
        Assert.Contains("text = \"A\"", failure, StringComparison.Ordinal);
    }
}
