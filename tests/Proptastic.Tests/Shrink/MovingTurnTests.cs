using System.Collections.Generic;
using System.Linq;
using Proptastic.Choices;
using Xunit;

namespace Proptastic.Tests.Shrink;

/// <summary>A turn of moving amounts, before shrinking is stuck (decision 212), on the shrink's own shrinker (decision 220).</summary>
public class MovingTurnTests
{
    private static Typed Start(ulong[] values, ulong[] bounds) =>
        new([.. values.Zip(bounds, (value, bound) => new Choice(value, bound))], Spans.None);

    [Fact]
    public void A_turn_that_helps_nothing_stops_at_its_share()
    {
        var start = Start([.. Enumerable.Repeat(1UL, 400)], [.. Enumerable.Repeat(255UL, 400)]);
        var shrinker = new Shrinker(start, 2_000, _ => Ran.Passing());
        shrinker.MoveAmounts();
        Assert.Equal((start, 0, Shrinker.MostMoving), (shrinker.Current, shrinker.Steps, shrinker.Runs));
    }

    [Fact]
    public void A_turn_runs_nothing_tried_before()
    {
        var shrinker = new Shrinker(Start([6, 0], [255, 255]), 2_000, _ => Ran.Passing());
        shrinker.MoveAmounts();
        var first = shrinker.Runs;
        Assert.True(first > 0);
        shrinker.MoveAmounts();
        Assert.Equal(first, shrinker.Runs);
    }

    /// <summary>
    /// A kept move may read other choices lower, as a list that ends sooner does: the search for
    /// the most to move goes on from there, not from where it began.
    /// </summary>
    [Fact]
    public void Each_step_is_from_the_best_so_far()
    {
        var thirds = new List<ulong>();
        var shrinker = new Shrinker(Start([60, 0, 1], [255, 255, 1]), 2_000, candidate =>
        {
            thirds.Add(candidate[2].Value);
            Choice[] drew = [.. candidate[..2], candidate[2] with { Value = 0 }];
            return candidate[0].Value >= 3 ? Ran.Failing(new Typed(drew, Spans.None)) : Ran.Passing();
        });
        shrinker.MoveAmounts();
        var values = shrinker.Current.Choices.Select(choice => choice.Value).ToArray();
        Assert.Equal(3UL, values[0]);
        Assert.Equal(0UL, values[^1]);
        // The first moves all of it, and passes; the next moves half, and is kept.
        Assert.Equal([1UL, 1UL], thirds.Take(2));
        Assert.NotEmpty(thirds.Skip(2));
        Assert.All(thirds.Skip(2), third => Assert.Equal(0UL, third));
    }
}
