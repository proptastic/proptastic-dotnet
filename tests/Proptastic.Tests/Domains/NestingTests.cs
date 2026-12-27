using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Domains;

/// <summary>
/// How deep a type that holds itself is drawn, as the contract's <c>nesting</c> says every edition
/// draws it (decision 221): each case's types written in C#, and the most of their values, one
/// inside the next, that 4,000 draws hold.
/// </summary>
public class NestingTests
{
    public record Twig(int Value, Twig? Left, Twig? Right);

    public abstract record Term;

    public record Number(int Value) : Term;

    public record Negated(Term Term) : Term;

    public record Sum(Term Left, Term Right) : Term;

    public record Folder(Files? Files);

    public record Files(Folder? Folder);

    public record Hour(Minute? First, Minute? Second);

    public record Minute(Second? Next);

    public record Second(Hour? Next);

    /// <summary>Each case's types, as the contract describes them, and the longest row 4,000 draws of them hold.</summary>
    private static readonly Dictionary<string, Func<int>> Longest = new()
    {
        ["a record of an integer and two optionals of itself"] = () => LongestOf<Twig>(Row),
        ["a sum type of an integer, one of itself, and two of itself"] = () => LongestOf<Term>(Row),
        ["two records, each of an optional of the other"] = () => LongestOf<Folder>(Row),
        ["three records in a ring, each of one or two optionals of the next"] = () => LongestOf<Hour>(Row),
    };

    public static TheoryData<string, int> Cases() =>
        [.. Contract.Contract.Section("nesting", "cases").AsArray()
            .Select(each => ((string)each!["types"]!, (int)each["longest"]!))];

    [Fact]
    public void A_draw_comes_back_into_a_type_as_many_times_as_the_contract_says() =>
        Assert.Equal(ByType.Deep, (int)Contract.Contract.Section("nesting", "levels"));

    [Theory]
    [MemberData(nameof(Cases))]
    public void Each_case_nests_as_deep_as_the_contract_says(string types, int longest)
    {
        Assert.True(Longest.TryGetValue(types, out var drawn), $"no C# types for the contract's case: {types}");
        Assert.Equal(longest, drawn());
    }

    private static int LongestOf<T>(Func<T, int> row) =>
        Enumerable.Range(0, 4_000).Max(draw => row(Source.Random(0x5eed + (ulong)draw).Draw(Any<T>())));

    private static int Row(Twig? twig) => twig is null ? 0 : 1 + Math.Max(Row(twig.Left), Row(twig.Right));

    private static int Row(Term term) => term switch
    {
        Negated negated => 1 + Row(negated.Term),
        Sum sum => 1 + Math.Max(Row(sum.Left), Row(sum.Right)),
        _ => 1,
    };

    private static int Row(Folder? folder) => folder is null ? 0 : 1 + Row(folder.Files);

    private static int Row(Files? files) => files is null ? 0 : 1 + Row(files.Folder);

    private static int Row(Hour? hour) => hour is null ? 0 : 1 + Math.Max(Row(hour.First), Row(hour.Second));

    private static int Row(Minute? minute) => minute is null ? 0 : 1 + Row(minute.Next);

    private static int Row(Second? second) => second is null ? 0 : 1 + Row(second.Next);
}
