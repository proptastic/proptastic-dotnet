using System.Collections.Generic;
using System.Linq;
using Proptastic.Stateful;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Stateful;

/// <summary>Which steps a random run keeps, and how each is picked among them (decision 222).</summary>
public class SwarmTests
{
    /// <summary>The steps a random run of <paramref name="kinds"/> from <paramref name="seed"/> picks, <paramref name="count"/> times.</summary>
    private static HashSet<int> Picked(ulong seed, int kinds, int count)
    {
        var source = Source.Random(seed);
        source.OpenRun(kinds);
        return [.. Enumerable.Range(0, count).Select(_ => source.Step(kinds))];
    }

    /// <summary>Twelve steps, none doing anything, each named for where it's declared.</summary>
    private static Steps<List<int>> Twelve() =>
        Enumerable.Range(0, 12).Aggregate(
            Steps(() => new List<int>()),
            (steps, place) => steps.Step($"step{place}", held => held.Add(place)));

    [Fact]
    public void Three_runs_in_four_keep_every_step()
    {
        var every = Enumerable.Range(0, 2000).Count(seed => Picked((ulong)seed, 12, 200).Count == 12);
        Assert.InRange(every, 1400, 1600);
    }

    [Fact]
    public void With_three_steps_one_run_in_eight_keeps_one_alone()
    {
        var alone = Enumerable.Range(0, 2000).Count(seed => Picked((ulong)seed, 3, 100).Count == 1);
        Assert.InRange(alone, 190, 310);
    }

    [Fact]
    public void Every_subset_of_the_steps_but_none_comes_up()
    {
        var subsets = Enumerable.Range(0, 400)
            .Select(seed => string.Join(",", Picked((ulong)seed, 3, 100).Order()))
            .ToHashSet();
        Assert.Equal(["0", "0,1", "0,1,2", "0,2", "1", "1,2", "2"], subsets.Order());
    }

    [Fact]
    public void No_step_is_picked_more_for_where_its_declared()
    {
        var domain = new StepsDomain<List<int>>(Twelve());
        var counts = new int[12];
        for (var seed = 0UL; seed < 20_000; seed++)
        {
            foreach (var step in domain.Draw(Source.Random(seed)).Steps)
            {
                counts[step.Kind]++;
            }
        }
        var mean = counts.Average();
        Assert.All(counts, count => Assert.InRange(count, mean * 0.9, mean * 1.1));
    }

    [Fact]
    public void A_run_replays_and_each_pick_is_kept_as_its_place_among_them_all()
    {
        var domain = new StepsDomain<List<int>>(Twelve());
        for (var seed = 0UL; seed < 200; seed++)
        {
            var source = Source.Random(seed);
            var drawn = domain.Draw(source).Steps.Select(step => step.Kind);
            var choices = source.Choices.Choices;
            var replayed = domain.Draw(Source.Replay(choices)).Steps.Select(step => step.Kind);
            Assert.Equal(drawn, replayed);
            Assert.All(choices, choice => Assert.Contains(choice.Bound, new ulong[] { 1, 11 }));
        }
    }

    [Fact]
    public void A_replay_flips_no_coins()
    {
        var source = Source.Replay([]);
        source.OpenRun(12);
        Assert.Equal(0, source.Step(12));
        Assert.Equal(0UL, source.Among([3, 1]));
    }
}
