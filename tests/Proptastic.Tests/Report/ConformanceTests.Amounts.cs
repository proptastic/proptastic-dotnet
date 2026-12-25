using System;
using System.Collections.Generic;
using System.Linq;
using Proptastic.Choices;
using Xunit;
using static Proptastic.Properties;
using static Proptastic.Tests.Contract.Contract;

namespace Proptastic.Tests.Report;

/// <summary>
/// Which two numbers trade an amount, though they start at different minimums (decision 216): the
/// contract's <c>shrinks.amounts</c>, which every edition's shrink comes to run for run.
/// </summary>
public partial class ConformanceTests
{
    /// <summary>Two whole numbers, as a record holds them.</summary>
    private sealed record Pair(long Left, long Right)
    {
        public bool SumsTo1000() => Left + Right == 1_000;

        public bool Overflows() => unchecked(Left + Right) < 0;
    }

    /// <summary>A pair's domain and when it fails.</summary>
    private sealed record Amounts(Domain<Pair> Domain, Func<Pair, bool> Fails);

    private static Amounts To1000(Domain<long> left, Domain<long> right) =>
        new(Domain(left, right, (one, two) => new Pair(one, two)), pair => pair.SumsTo1000());

    private static Integers<long> From(long least, long most) => Integers<long>().AtLeast(least).AtMost(most);

    /// <summary>Each of the contract's amounts shrinks, by its name.</summary>
    private static readonly Dictionary<string, Amounts> AmountsByName = new()
    {
        ["a pair that overflows"] = new(
            Domain(Integers<long>().AtLeast(1), Integers<long>().AtLeast(0), (one, two) => new Pair(one, two)),
            pair => pair.Overflows()),
        ["from 1 and from 0"] = To1000(From(1, 1_000), From(0, 1_000)),
        ["one below 0"] = To1000(From(-1_000, 1_000), From(0, 1_000)),
        ["unlike mosts"] = To1000(From(1, 999), From(1, 1_000)),
        ["unlike types"] = new(
            Domain(From(1, 1_000), Integers().AtLeast(0).AtMost(1_000), (one, two) => new Pair(one, two)),
            pair => pair.SumsTo1000()),
    };

    [Fact]
    public void An_amounts_shrink_is_every_editions_shrink()
    {
        var shrinks = Section("shrinks", "amounts", "shrinks").AsArray();
        var names = new HashSet<string>();
        foreach (var each in shrinks)
        {
            var name = (string)each!["name"]!;
            names.Add(name);
            var ended = ShrunkAmounts(AmountsByName[name], ChoiceSequence.Parse((string)each["from"]!).Choices);
            Assert.Equal(
                (name, (string)each["found"]!, (int)each["runs"]!, (int)each["steps"]!),
                (name, new ChoiceSequence(ended.Choices.Choices).Text, ended.Runs, ended.Steps));
        }
        Assert.Equal(AmountsByName.Keys.Order(), names.Order());
    }

    /// <summary>What a property's shrink takes <paramref name="start"/>, which fails, to.</summary>
    private static Shrunk ShrunkAmounts(Amounts amounts, IReadOnlyList<Choice> start)
    {
        Ran Run(Source source) =>
            amounts.Fails(source.Draw(amounts.Domain, Label.Draw)) ? Ran.Failing(source.Typed) : Ran.Passing(source.Typed);
        var first = Run(Source.Spanned(start));
        Assert.True(first.Failed);
        return Shrinker.ShrinkRelated(first.Drawn!, candidate => Run(Source.Spanned(candidate)));
    }
}
