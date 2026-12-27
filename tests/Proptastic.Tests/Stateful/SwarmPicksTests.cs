using System.Collections.Generic;
using System.Linq;
using Proptastic.Stateful;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Stateful;

/// <summary>What a random run leaves out, and what it doesn't: only steps, and cases at a step's first pick among several (decision 222).</summary>
public class SwarmPicksTests
{
    /// <summary>
    /// Of 2,000 runs of <paramref name="steps"/> that take <paramref name="kind"/> at least 6
    /// times, the share whose every one drew the same value: rare where each is drawn from all.
    /// </summary>
    private static double SameEveryTime<TState>(Steps<TState> steps, int kind)
    {
        var domain = new StepsDomain<TState>(steps);
        var (often, same) = (0, 0);
        for (var seed = 0UL; seed < 2_000; seed++)
        {
            var drawn = domain.Draw(Source.Random(seed)).Steps.Where(step => step.Kind == kind).Select(step => step.Drawn[0]).ToList();
            if (drawn.Count >= 6)
            {
                often++;
                same += drawn.Distinct().Count() == 1 ? 1 : 0;
            }
        }
        Assert.True(often > 100, $"only {often} runs took the step 6 times");
        return (double)same / often;
    }

    [Fact]
    public void A_named_steps_arguments_are_drawn_from_all_their_values_in_every_run()
    {
        var steps = Steps(() => new List<string>())
            .Step("put", Elements("a", "b", "c"), (held, item) => held.Add(item))
            .Step("clear", held => held.Clear());
        Assert.InRange(SameEveryTime(steps, 0), 0.0, 0.03);
    }

    [Fact]
    public void A_step_domain_of_one_case_leaves_nothing_inside_it_out()
    {
        var steps = Steps(() => new List<int>(), Elements(1, 2, 3), (held, item) => held.Add(item));
        Assert.Equal(1, steps.Cases);
        Assert.InRange(SameEveryTime(steps, 0), 0.0, 0.03);
    }

    [Fact]
    public void A_pick_among_one_case_doesnt_use_up_the_steps_turn()
    {
        var restricted = 0;
        for (var seed = 0UL; seed < 400; seed++)
        {
            var source = Source.Random(seed);
            source.OpenRun(1);
            var picks = Enumerable.Range(0, 100).Select(_ => source.Stepping(cases: true, () => (One: source.Among(1), Two: source.Among(2)))).ToList();
            Assert.All(picks, pick => Assert.Equal(0UL, pick.One));
            restricted += picks.Select(pick => pick.Two).Distinct().Count() == 1 ? 1 : 0;
        }
        Assert.InRange(restricted, 50, 100);
    }

    [Fact]
    public void A_pick_is_recorded_by_its_place_among_them_all()
    {
        var domain = new StepsDomain<List<int>>(Enumerable.Range(0, 3).Aggregate(
            Steps(() => new List<int>()),
            (steps, place) => steps.Step($"step{place}", held => held.Add(place))));
        var alone = new int[3];
        for (var seed = 0UL; seed < 2_000; seed++)
        {
            var source = Source.Random(seed);
            var kinds = domain.Draw(source).Steps.Select(step => step.Kind).ToList();
            var picks = source.Choices.Choices.Where(choice => choice.Bound == 2).Select(choice => (int)choice.Value);
            Assert.Equal(kinds, picks);
            if (kinds.Count >= 8 && kinds.Distinct().Count() == 1)
            {
                alone[kinds[0]]++;
            }
        }
        Assert.All(alone, runs => Assert.InRange(runs, 10, 60));
    }

    [Fact]
    public void A_case_pick_is_recorded_by_its_place_among_them_all()
    {
        ulong[] weights = [1, 2, 3, 4];
        ulong[] starts = [0, 1, 3, 6];
        var alone = new int[4];
        for (var seed = 0UL; seed < 2_000; seed++)
        {
            var source = Source.Random(seed);
            source.OpenRun(1);
            var picks = Enumerable.Range(0, 20).Select(_ => source.Stepping(cases: true, () => source.Among(weights))).ToList();
            Assert.Equal(picks, source.Choices.Choices.Select(choice => choice.Value));
            Assert.All(source.Choices.Choices, choice => Assert.Equal(9UL, choice.Bound));
            var cases = picks.Select(pick => starts.Count(start => start <= pick) - 1).Distinct().ToList();
            alone[cases[0]] += cases.Count == 1 ? 1 : 0;
        }
        Assert.All(alone, runs => Assert.InRange(runs, 10, 200));
    }
}
