// The pattern pages' properties, each failing on the bug its page finds.
using Proptastic;
using Proptastic.Docs.Support;
using Xunit;
using static Proptastic.Properties;

namespace Patterns;

[FailsOnPurpose("patterns")]
public class PatternsTests
{
    // snippet: commutativity
    [Fact]
    public void CombiningBasketsInEitherOrderAgrees()
    {
        ForAll(Baskets(), Baskets())
            .Check((mine, yours) =>
            {
                var oneWay = Patterns.Baskets.Combine(mine, yours);
                var otherWay = Patterns.Baskets.Combine(yours, mine);
                Assert.Equal(oneWay, otherWay);
            });
    }

    static Domain<Dictionary<string, int>> Baskets() =>
        Maps(Elements("apple", "pear"), Integers().AtLeast(1).AtMost(9));
    // end snippet

    // snippet: conservation
    [Fact]
    public void SplittingABillKeepsEveryCent()
    {
        var totals = Integers<long>().AtLeast(0).AtMost(100_000);
        ForAll(totals, Integers().AtLeast(1).AtMost(12))
            .Check((totalInCents, people) =>
            {
                var shares = Bill.Split(totalInCents, people);
                var paid = shares.Sum();

                Assert.Equal(totalInCents, paid);
            });
    }
    // end snippet

    // snippet: idempotence
    [Fact]
    public void TidyingTwiceIsTidyingOnce()
    {
        ForAll(Names())
            .Check(name =>
            {
                var once = Patterns.Names.Tidy(name);
                var twice = Patterns.Names.Tidy(once);

                Assert.Equal(once, twice);
            });
    }
    // end snippet

    // snippet: names
    /// <summary>
    /// Names as people type them: words, with any number of spaces around them.
    /// </summary>
    static Domain<string> Names() =>
        Lists(Elements("Ada", " ", "Lovelace"))
            .OfSize(AtMost(12))
            .Map(parts => string.Concat(parts));
    // end snippet

    // snippet: invariant
    [Fact]
    public void APlaylistNeverHoldsMoreThanFiveSongs()
    {
        ForAll(Lists(Changes()).OfSize(AtMost(20)))
            .Check(changes =>
            {
                var playlist = new Playlist();

                foreach (var change in changes)
                {
                    change.ApplyTo(playlist);

                    var count = playlist.Count;
                    Assert.True(count <= 5, $"the playlist holds {count}");
                }
            });
    }
    // end snippet

    // snippet: changes
    static Domain<PlaylistChange> Changes() =>
        OneOf(
            Songs().Map(PlaylistChange (song) => new AddSong(song)),
            Songs().Map(PlaylistChange (song) => new RemoveSong(song)));

    static Domain<string> Songs() => Elements("Blackbird", "Yesterday");
    // end snippet

    // snippet: order-laws
    [Fact]
    public void ByPriorityIsAnOrder()
    {
        ForAll(Integers()).CheckOrdering(Tasks.ByPriority);
    }
    // end snippet

    // snippet: equality-laws
    [Fact]
    public void IdentifiersAreEqualAsTheyHash()
    {
        var identifiers = Strings().From(Letters, Properties.Digits, "_-")
            .Map(text => new Identifier(text));
        ForAll(identifiers).CheckEquals();
    }
    // end snippet

    // snippet: metamorphic
    [Fact]
    public void AHeavierParcelNeverCostsLess()
    {
        var weights = Integers().AtLeast(1).AtMost(10_000);
        ForAll(weights, weights)
            .Check((weightInGrams, extraGrams) =>
            {
                var lighter = Shipping.CostInCents(weightInGrams);
                var heavier = Shipping.CostInCents(weightInGrams + extraGrams);

                var message = $"the heavier parcel costs {heavier}";
                Assert.True(heavier >= lighter, message);
            });
    }
    // end snippet

    // snippet: reference
    [Fact]
    public void BinarySearchAgreesWithAScan()
    {
        ForAll(SortedLists(), Digits())
            .Check((sorted, target) =>
            {
                var expected = sorted.Contains(target);

                Assert.Equal(expected, Search.Contains(sorted, target));
            });
    }

    static Domain<List<int>> SortedLists() =>
        Lists(Digits()).Map(values => values.Order().ToList());

    static Domain<int> Digits() => Integers().AtLeast(0).AtMost(9);
    // end snippet

    // snippet: round-trip
    [Fact]
    public void ParsingUndoesFormatting()
    {
        ForAll(Integers().AtLeast(0).AtMost(1_000_000))
            .Check(cents => Assert.Equal(cents, Money.Parse(Money.Format(cents))));
    }
    // end snippet

    // snippet: time-round-trip
    [Fact]
    public void ATimeReadsBackAsItWasWritten()
    {
        ForAll(Times().Every(TimeSpan.FromMinutes(1)))
            .Check(time =>
            {
                var read = Stamps.ReadTime(Stamps.Time(time));
                Assert.Equal(time.ToTimeSpan(), read.ToTimeSpan());
            });
    }
    // end snippet

    // snippet: date-round-trip
    [Fact]
    public void ADateReadsBackAsItWasWritten()
    {
        ForAll(Dates())
            .Check(date =>
            {
                var text = Stamps.Date(date);
                Assert.Equal(date, Stamps.ReadDate(text));
            });
    }
    // end snippet
}

public class PatternsPageTests
{
    private const string Class = "Patterns.PatternsTests.";

    [Fact]
    public void The_failures_are_the_pattern_pages() =>
        Failing.Capture(
            "patterns",
            new("commutativity", Class + "CombiningBasketsInEitherOrderAgrees"),
            new("conservation", Class + "SplittingABillKeepsEveryCent"),
            new("idempotence", Class + "TidyingTwiceIsTidyingOnce"),
            new("invariant", Class + "APlaylistNeverHoldsMoreThanFiveSongs"),
            new("order-laws", Class + "ByPriorityIsAnOrder"),
            new("equality-laws", Class + "IdentifiersAreEqualAsTheyHash"),
            new("metamorphic", Class + "AHeavierParcelNeverCostsLess"),
            new("reference", Class + "BinarySearchAgreesWithAScan"),
            new("round-trip", Class + "ParsingUndoesFormatting"),
            new("time-round-trip", Class + "ATimeReadsBackAsItWasWritten"),
            new("date-round-trip", Class + "ADateReadsBackAsItWasWritten"));
}
