using System;
using System.Collections.Generic;
using System.Linq;
using Proptastic.Random;

namespace Proptastic;

/// <summary>
/// Which steps a random run of them keeps (decision 222): at the run's start, one run in four
/// leaves steps out, each kept as a fair coin falls, one picked evenly where none is; the rest
/// keep every step.
/// Each pick is even among those kept, and is recorded as the step's place among them all, so a
/// replay, the shrinker and a pin read it as they read any pick: the coins aren't kept. Steps as
/// values keep their cases the same way, at a step's first pick among several.
/// </summary>
internal sealed class Swarm
{
    /// <summary>How likely a run is to leave steps out: one in four, so a model whose steps must mix loses few runs.</summary>
    private const double LeavingOut = 0.25;

    /// <summary>The places of the steps kept; null where every one is.</summary>
    private readonly int[]? kinds;

    /// <summary>Whether a coin keeps cases: false where the run keeps every step.</summary>
    private readonly bool coins;

    /// <summary>The cases kept, of how many, once the run's first step as a value picked one.</summary>
    private (int Count, int[] Kept)? cases;

    private Swarm(int[]? kinds) => (this.kinds, coins) = (kinds, kinds is not null);

    /// <summary>Whether the next pick among several cases is a step's first, so restricted.</summary>
    internal bool Stepping { get; set; }

    /// <summary>The steps of <paramref name="count"/> a run keeps, by its chance and coins from <paramref name="random"/>.</summary>
    internal static Swarm Flipped(ref SplitMix64 random, int count) =>
        new(random.Unit() < LeavingOut ? Kept(ref random, count) : null);

    /// <summary>A step's place among all <paramref name="count"/>, picked evenly among those kept.</summary>
    internal ulong Kind(ref SplitMix64 random, int count) =>
        kinds is null ? random.UpTo((ulong)(count - 1)) : (ulong)kinds[(int)random.UpTo((ulong)(kinds.Length - 1))];

    /// <summary>
    /// A pick in 0 to the total of <paramref name="weights"/>, among the cases kept by their
    /// weights: the run's first such pick says which are kept; one among a number of cases
    /// other than that one's is among them all.
    /// </summary>
    internal ulong Case(ref SplitMix64 random, IReadOnlyList<ulong> weights)
    {
        var total = weights.Aggregate(0UL, (sum, weight) => sum + weight);
        if (coins && cases is null)
        {
            cases = (weights.Count, Kept(ref random, weights.Count));
        }
        if (cases is not { } run || run.Count != weights.Count)
        {
            return random.UpTo(total - 1);
        }
        var within = random.UpTo(run.Kept.Aggregate(0UL, (sum, kept) => sum + weights[kept]) - 1);
        return Placed(weights, run.Kept, within);
    }

    /// <summary>The pick among all <paramref name="weights"/> that <paramref name="within"/>, a pick among the <paramref name="kept"/> cases' weights alone, falls on.</summary>
    private static ulong Placed(IReadOnlyList<ulong> weights, int[] kept, ulong within)
    {
        var at = 0;
        while (within >= weights[kept[at]])
        {
            within -= weights[kept[at]];
            at++;
        }
        return weights.Take(kept[at]).Aggregate(0UL, (sum, weight) => sum + weight) + within;
    }

    /// <summary>The places of <paramref name="count"/> kept each as a coin falls; one picked evenly where none is.</summary>
    private static int[] Kept(ref SplitMix64 random, int count)
    {
        var kept = new List<int>();
        for (var place = 0; place < count; place++)
        {
            if (Coin(ref random))
            {
                kept.Add(place);
            }
        }
        return kept.Count > 0 ? [.. kept] : [(int)random.UpTo((ulong)(count - 1))];
    }

    /// <summary>A fair coin: heads, true, as likely as tails.</summary>
    private static bool Coin(ref SplitMix64 random) => (random.Next() >> 63) == 1;
}

// What a run of steps draws from a source: its coins at the start, and each pick among the steps
// kept (decision 222). A plain comment, as the public reference shows the type's own summary, in
// Source.cs.
public sealed partial class Source
{
    /// <summary>The steps the run being drawn keeps; null on a replay, or where none is being drawn.</summary>
    private Swarm? swarm;

    /// <summary>
    /// Opens a run of <paramref name="kinds"/> steps' span, as <see cref="Open"/> does, flipping
    /// its coins where it's drawn at random: from the start of a try, or as a part of a replay
    /// drawn afresh that is the run itself. Elsewhere, its steps are picked evenly among them all.
    /// </summary>
    internal int? OpenRun(int kinds)
    {
        var span = Open(Label.Steps);
        var own = inside is not { } part || part.Span == span;
        swarm = afresh && own ? Swarm.Flipped(ref random, kinds) : null;
        return span;
    }

    /// <summary>Ends a run's span, which <see cref="OpenRun"/> gave.</summary>
    internal void CloseRun(int? span)
    {
        Close(span);
        swarm = null;
    }

    /// <summary>
    /// Which of <paramref name="count"/> steps to take: at random, evenly among those the run
    /// keeps; kept as its place among them all, up to <paramref name="count"/> less one, so it
    /// replays and shrinks as any choice does.
    /// </summary>
    internal int Step(int count)
    {
        var bound = (ulong)(count - 1);
        if (WrittenAhead(bound) is { } ahead)
        {
            return (int)Record(ahead, bound);
        }
        var value = !afresh ? Replayed(bound) : swarm?.Kind(ref random, count) ?? random.UpTo(bound);
        return (int)Record(value, bound);
    }

    /// <summary>
    /// What <paramref name="draw"/> draws of a step, its first pick among several cases restricted
    /// to the cases the run keeps where <paramref name="cases"/> says it's a step as a value whose
    /// domain counts more than one.
    /// </summary>
    internal T Stepping<T>(bool cases, Func<T> draw)
    {
        if (swarm is not { } run || !cases)
        {
            return draw();
        }
        run.Stepping = true;
        try
        {
            return draw();
        }
        finally
        {
            run.Stepping = false;
        }
    }

    /// <summary>
    /// A pick among cases of <paramref name="weights"/>, in 0 to their total less one, drawn as
    /// <see cref="Even"/> draws one; but where it's a step's first pick among several, at random
    /// among the cases the run keeps, by their weights.
    /// </summary>
    internal ulong Among(IReadOnlyList<ulong> weights)
    {
        if (swarm is not { Stepping: true } run || weights.Count < 2)
        {
            return Even(weights.Aggregate(0UL, (sum, weight) => sum + weight) - 1);
        }
        run.Stepping = false;
        var total = weights.Aggregate(0UL, (sum, weight) => sum + weight);
        return Record(afresh ? run.Case(ref random, weights) : Replayed(total - 1), total - 1);
    }

    /// <summary>A pick among <paramref name="count"/> values, each as likely, as <see cref="Among(IReadOnlyList{ulong})"/> picks.</summary>
    internal ulong Among(int count) =>
        swarm is { Stepping: true } && count > 1 ? Among([.. Enumerable.Repeat(1UL, count)]) : Even((ulong)(count - 1));
}
