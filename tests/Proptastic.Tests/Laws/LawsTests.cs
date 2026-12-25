using System;
using System.Collections.Generic;
using System.Linq;
using Proptastic.Tests.Isolation;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Laws;

/// <summary>Equality's and ordering's laws, checks that end a one-draw chain (decisions 150, 151, 171 and 172).</summary>
public class LawsTests
{
    private static readonly Comparer<int> After = Comparer<int>.Create((_, _) => 1);

    /// <summary>The failure <paramref name="property"/> throws, in folders of its own.</summary>
    private static PropertyFailedException Failure(Action property)
    {
        using var own = OwnFoldersAttribute.Fresh();
        return Assert.Throws<PropertyFailedException>(property);
    }

    /// <summary>What broke the laws of <paramref name="comparer"/> over the example <paramref name="a"/>, <paramref name="b"/> and <paramref name="c"/>.</summary>
    private static string Broken(IComparer<int> comparer, int a, int b, int c) =>
        Failure(() => ForAll(Integers()).Example(a, b, c).Tries(0).CheckOrdering(comparer)).InnerException!.Message;

    [Fact]
    public void A_total_order_passes()
    {
        using var own = OwnFoldersAttribute.Fresh();
        ForAll(Integers()).Seed(0x5eed).CheckOrdering();
        ForAll(Strings()).Seed(0x5eed).CheckOrdering(StringComparer.Ordinal);
        ForAll(Doubles()).Seed(0x5eed).CheckOrdering();
        ForAll(Lists(Integers())).Seed(0x5eed).CheckEquals();
    }

    /// <summary>NaN is neither below nor above another double by &lt; and &gt;, so an order by them calls it level with both.</summary>
    [Fact]
    public void A_comparer_that_ignores_nan_fails_antisymmetric_or_transitive()
    {
        var byOperators = Comparer<double>.Create((x, y) => x < y ? -1 : x > y ? 1 : 0);
        var failure = Failure(() => ForAll(Doubles()).Seed(0x5eed).Tries(1_000).CheckOrdering(byOperators));
        Assert.Matches("^(antisymmetric|transitive): ", failure.InnerException!.Message);
        Assert.Contains("NaN", failure.Message, StringComparison.Ordinal);
        Assert.Contains("pin it: .Example(/* a */ ", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Each_order_law_says_what_broke_it()
    {
        Assert.Equal("reflexive: Compare(a, a) is 1, not 0", Broken(After, 1, 2, 3));
        var lopsided = Comparer<int>.Create((x, y) => x < y ? -1 : 0);
        Assert.Equal("antisymmetric: Compare(a, b) is -1 and Compare(b, a) is 0", Broken(lopsided, 1, 2, 3));
        Assert.Equal("antisymmetric: Compare(b, c) is -1 and Compare(c, b) is 0", Broken(lopsided, 2, 2, 3));
        // Level within 1: 1 and 2 are, 2 and 3 are, but 1 and 3 aren't.
        var near = Comparer<int>.Create((x, y) => Math.Abs(x - y) <= 1 ? 0 : x.CompareTo(y));
        Assert.Equal("transitive: Compare(a, b) is 0, but Compare(a, c) is negative and Compare(b, c) is 0", Broken(near, 1, 2, 3));
        // Rock, paper, scissors.
        var beats = Comparer<int>.Create((x, y) => x == y ? 0 : (x - y + 3) % 3 == 1 ? 1 : -1);
        Assert.Equal("transitive: Compare(a, b) is positive and Compare(b, c) is positive, but Compare(a, c) is negative", Broken(beats, 2, 1, 0));
    }

    private sealed record Job(string Name, int Priority);

    private static readonly Comparer<Job> ByPriority = Comparer<Job>.Create((one, other) => one.Priority.CompareTo(other.Priority));

    [Fact]
    public void An_order_inconsistent_with_equals_only_warns_once_naming_the_pair()
    {
        var laws = new OrderLaws<Job>(ByPriority);
        laws.Check(new Job("Ada", 1), new Job("Bob", 1), new Job("Ada", 1));
        laws.Check(new Job("Cy", 2), new Job("Di", 2), new Job("Cy", 2));
        Assert.Equal(
            "! consistent with equals: Compare(a, b) is 0, but a.Equals(b) is false, with a = Job { Name = \"Ada\", Priority = 1 } and b = Job { Name = \"Bob\", Priority = 1 }: "
            + "a SortedSet or SortedDictionary ordered so keeps only one of them",
            laws.Warning);
        var apart = new OrderLaws<int>(Comparer<int>.Create((_, _) => 0));
        apart.Check(1, 1, 1);
        Assert.Null(apart.Warning);
        using var own = OwnFoldersAttribute.Fresh();
        ForAll(Domain(Strings(), Integers().AtLeast(1).AtMost(3), (name, priority) => new Job(name, priority))).Seed(0x5eed).CheckOrdering(ByPriority);
    }

    /// <summary>An address equal ignoring case, but hashed as written.</summary>
    private sealed class Email(string text)
    {
        public string Text => text;

        public override bool Equals(object? obj) => obj is Email other && string.Equals(text, other.Text, StringComparison.OrdinalIgnoreCase);

        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(text);

        public override string ToString() => text;
    }

    /// <summary>Equal to anything, itself and null too.</summary>
    private sealed class Agreeable(int number)
    {
        public int Number => number;

        public override bool Equals(object? obj) => true;

        public override int GetHashCode() => 0;
    }

    /// <summary>Equal to nothing, itself too.</summary>
    private sealed class Never(int number)
    {
        public int Number => number;

        public override bool Equals(object? obj) => false;

        public override int GetHashCode() => number;
    }

    /// <summary>Throws when asked whether it equals null.</summary>
    private sealed class Nullish(int number)
    {
        public int Number => number;

        public override bool Equals(object? obj) => obj!.GetHashCode() == number;

        public override int GetHashCode() => number;
    }

    /// <summary>Equal to one less, as an order that only looks one way does.</summary>
    private sealed class Lopsided(int number)
    {
        public int Number => number;

        public override bool Equals(object? obj) => obj is Lopsided other && (other.Number == number || other.Number == number - 1);

        public override int GetHashCode() => 0;
    }

    [Fact]
    public void Each_equality_law_is_named_and_says_what_broke_it()
    {
        static string Said<T>(Domain<T> domain) => Failure(() => ForAll(domain).Seed(0x5eed).CheckEquals()).InnerException!.Message;
        Assert.Equal("reflexive: a.Equals(a) is false", Said(Integers().Map(number => new Never(number))));
        Assert.Equal("null: a.Equals(null) is true", Said(Integers().Map(number => new Agreeable(number))));
        Assert.StartsWith("null: a.Equals(null) threw System.NullReferenceException: ", Said(Integers().Map(number => new Nullish(number))), StringComparison.Ordinal);
        Assert.StartsWith("symmetric: ", Said(Integers().AtLeast(0).AtMost(3).Map(number => new Lopsided(number))), StringComparison.Ordinal);
    }

    /// <summary>Measured for decision 171: found within 100 tries, as the near draw swaps a letter's case, and shrunk to one letter both ways.</summary>
    [Fact]
    public void An_equals_that_ignores_case_is_found_within_100_tries()
    {
        var emails = Strings().From("abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789@.").Map(text => new Email(text));
        var failure = Failure(() => ForAll(emails).Seed(0x5eed).Tries(100).CheckEquals());
        Assert.Matches("^hash: (a|b)\\.Equals\\((b|c)\\), but ", failure.InnerException!.Message);
        // One letter both ways: an Email isn't written as C#, so its pin is the seed.
        Assert.Contains("shrunk counterexample: a = , b = a, c = A", failure.Message.Split('\n').Select(line => line.Trim()));
    }

    [Fact]
    public void An_example_is_the_three_values()
    {
        var near = Comparer<int>.Create((x, y) => Math.Abs(x - y) <= 1 ? 0 : x.CompareTo(y));
        var failure = Failure(() => ForAll(Integers()).Example(1, 2, 3).Tries(0).CheckOrdering(near));
        Assert.Contains("counterexample: a = 1, b = 2, c = 3", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_three_value_example_is_for_the_laws_and_a_laws_example_is_three_values()
    {
        var three = Assert.Throws<InvalidOperationException>(() => ForAll(Integers()).Example(1, 2, 3).Check(_ => { }));
        Assert.Equal(
            "proptastic: an example of three values, .Example(a, b, c), is for CheckEquals() and CheckOrdering(…): .Check(…) draws one, pinned as .Example(a)",
            three.Message);
        var one = Assert.Throws<InvalidOperationException>(() => ForAll(Integers()).Example(1).CheckEquals());
        Assert.Equal("proptastic: CheckEquals() draws three values, a, b and c: pin them as .Example(a, b, c)", one.Message);
        var ordering = Assert.Throws<InvalidOperationException>(() => ForAll(Integers()).Example(1).CheckOrdering(After));
        Assert.Equal("proptastic: CheckOrdering(…) draws three values, a, b and c: pin them as .Example(a, b, c)", ordering.Message);
    }

    /// <summary>The chain's tries and seed apply, and so do the domain's own filters, as each of a, b and c is drawn from it.</summary>
    [Fact]
    public void The_laws_take_the_chains_settings_and_the_domains_filter()
    {
        var seen = new List<int>();
        var watching = Comparer<int>.Create((x, y) =>
        {
            seen.Add(x);
            return x.CompareTo(y);
        });
        using var own = OwnFoldersAttribute.Fresh();
        ForAll(Integers().Filter(number => number % 2 == 0)).Seed(0x5eed).Tries(7).CheckOrdering(watching);
        Assert.All(seen, number => Assert.Equal(0, number % 2));
        Assert.NotEmpty(seen);
    }
}
