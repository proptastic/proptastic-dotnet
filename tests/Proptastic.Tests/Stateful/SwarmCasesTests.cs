using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Proptastic.Tests.Stateful;

/// <summary>How a random run keeps the cases of steps as values: at each step's first pick among several (decision 222).</summary>
public class SwarmCasesTests
{
    /// <summary>A pick between two cases, weighing 3 and 1.</summary>
    private static readonly ulong[] Weighted = [3, 1];

    /// <summary>A random run's steps from <paramref name="seed"/>, as values, 100 of them, each the picks <paramref name="draw"/> makes.</summary>
    private static List<T> Run<T>(ulong seed, Func<Source, T> draw)
    {
        var source = Source.Random(seed);
        source.OpenRun(1);
        return [.. Enumerable.Range(0, 100).Select(_ => source.Stepping(cases: true, () => draw(source)))];
    }

    [Fact]
    public void A_pick_outside_steps_draws_what_it_always_drew()
    {
        for (var seed = 0UL; seed < 100; seed++)
        {
            Assert.Equal(Source.Random(seed).Even(3), Source.Random(seed).Among(Weighted));
            Assert.Equal(Source.Random(seed).Even(4), Source.Random(seed).Among(5));
        }
    }

    [Fact]
    public void The_case_pick_keeps_its_weights_and_its_bound()
    {
        var (heavy, light) = (0, 0);
        for (var seed = 0UL; seed < 400; seed++)
        {
            var picks = Run(seed, source => source.Among(Weighted));
            Assert.All(picks, pick => Assert.InRange(pick, 0UL, 3UL));
            if (picks.Any(pick => pick < 3) && picks.Contains(3UL))
            {
                heavy += picks.Count(pick => pick < 3);
                light += picks.Count(pick => pick == 3);
            }
        }
        Assert.InRange((double)heavy / (heavy + light), 0.72, 0.78);
    }

    [Fact]
    public void Only_a_steps_first_pick_among_cases_is_kept_to_the_runs_cases()
    {
        var restricted = 0;
        for (var seed = 0UL; seed < 400; seed++)
        {
            var picks = Run(seed, source => (First: source.Among(2), Then: source.Among(2)));
            if (picks.Select(pick => pick.First).Distinct().Count() == 1)
            {
                restricted++;
                Assert.Equal(2, picks.Select(pick => pick.Then).Distinct().Count());
            }
        }
        Assert.InRange(restricted, 50, 100);
    }

    [Fact]
    public void A_pick_among_another_number_of_cases_is_among_them_all()
    {
        for (var seed = 0UL; seed < 400; seed++)
        {
            var source = Source.Random(seed);
            source.OpenRun(1);
            source.Stepping(cases: true, () => source.Among(2));
            var others = Enumerable.Range(0, 100).Select(_ => source.Stepping(cases: true, () => source.Among(3)));
            Assert.Equal(3, others.Distinct().Count());
        }
    }
}
