// How values are drawn: the page's domains, each drawn here, and the claims its prose makes of
// them, held by a run.
using System.Text.RegularExpressions;
using Proptastic;
using Xunit;
using static Proptastic.Properties;

namespace Concepts;

public partial class DrawingTests
{
    // snippet: quantities
    static Domain<int> Quantities() => Integers().AtLeast(1).AtMost(10_000);
    // end snippet

    // snippet: a-nan-bug
    static double Largest(List<double> numbers)
    {
        var largest = double.NegativeInfinity;
        foreach (var number in numbers)
        {
            if (number > largest)
            {
                largest = number;
            }
        }
        return largest;
    }
    // end snippet

    // snippet: mostly-buying
    static Domain<string> SidesMostlyBuying() =>
        Elements("BUY", "BUY", "BUY", "SELL");
    // end snippet

    // snippet: weighted-sides
    static Domain<string> SidesWeighted() =>
        OneOf(Weighted(3, Elements("BUY")), Elements("SELL"));
    // end snippet

    // snippet: century-edges
    static Domain<int> Years()
    {
        var years = Integers().AtLeast(1).AtMost(3000);
        return years.Edges(1600, 1700, 1800, 1900, 2000, 2100);
    }
    // end snippet

    // snippet: near-the-break
    static Domain<int> QuantitiesNearTheBreak() =>
        OneOf(Quantities(), Elements(999, 1_000, 1_001));
    // end snippet

    // snippet: sequences
    static Domain<string> Sequences() =>
        Strings().From("ACGT").OfLength(AtLeast(1), AtMost(12));
    // end snippet

    // snippet: longer-baskets
    static Domain<List<int>> LongerBaskets() =>
        Lists(Integers().AtLeast(1).AtMost(99)).AverageSize(20);
    // end snippet

    [Fact]
    public void Every_domain_on_the_page_draws_inside_its_bounds() =>
        ForAll(Quantities(), SidesMostlyBuying(), SidesWeighted()).Check((quantity, mostly, weighted) =>
        {
            Assert.InRange(quantity, 1, 10_000);
            Assert.Contains(mostly, (string[])["BUY", "SELL"]);
            Assert.Contains(weighted, (string[])["BUY", "SELL"]);
        });

    [Fact]
    public void The_rest_draw_inside_theirs_too() =>
        ForAll(Years(), QuantitiesNearTheBreak(), Sequences()).Check((year, quantity, sequence) =>
        {
            Assert.InRange(year, 1, 3000);
            Assert.InRange(quantity, 1, 10_000);
            Assert.Matches(Acgt(), sequence);
        });

    [Fact]
    public void Longer_baskets_hold_their_prices() =>
        ForAll(LongerBaskets()).Check(basket => Assert.All(basket, price => Assert.InRange(price, 1, 99)));

    [Fact]
    public void Largest_fails_against_math_max_on_nan()
    {
        // Enumerable.Max skips a NaN, as Largest does, unless every number is one: Math.Max doesn't.
        var failed = Assert.Throws<PropertyFailedException>(() =>
            ForAll(Lists(Doubles()).NonEmpty()).Seed(0x5eed)
                .Check(numbers => Assert.Equal(numbers.Aggregate(Math.Max), Largest(numbers))));
        Assert.Contains("numbers = [NaN]", failed.Message, StringComparison.Ordinal);
        Assert.Contains(".Example([double.NaN])", failed.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_filter_and_a_map_reach_110_from_every_seed()
    {
        foreach (var seed in Enumerable.Range(1, 20).Select(seed => (ulong)seed))
        {
            Assert.Equal("110", Shrunk(Integers().Filter(number => number % 10 == 0), seed));
            Assert.Equal("110", Shrunk(Integers().Map(number => number * 10), seed));
        }
    }

    private static string Shrunk(Domain<int> numbers, ulong seed)
    {
        var failed = Assert.Throws<PropertyFailedException>(() => ForAll(numbers).Seed(seed).Check(number => Assert.True(number <= 100)));
        return Counterexample().Match(failed.Message).Groups["value"].Value;
    }

    [GeneratedRegex("^[ACGT]{1,12}$")]
    private static partial Regex Acgt();

    [GeneratedRegex("counterexample: number = (?<value>-?[0-9_]+)")]
    private static partial Regex Counterexample();
}
