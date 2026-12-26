using System;
using System.Collections.Generic;
using System.Linq;
using Proptastic.Choices;
using Proptastic.Random;

namespace Proptastic;

/// <summary>The choices a source hands its domains, each drawn afresh or read back, and kept.</summary>
public sealed partial class Source
{
    /// <summary>
    /// A choice in 0 to <paramref name="bound"/>. Drawn at random it is the bound one time in 16;
    /// else up to 3, up to 255, or any, each a third of the rest.
    /// </summary>
    internal ulong Choice(ulong bound)
    {
        if (WrittenAhead(bound) is { } ahead)
        {
            return Record(ahead, bound);
        }
        return Record(afresh ? Leaning(ref random, bound) : Replayed(bound), bound);
    }

    /// <summary>
    /// A choice in 0 to <paramref name="bound"/> that, drawn at random, is as likely to be any one
    /// as another: for picking among equals, where leaning to small ones would weigh the first
    /// more. It's kept as any choice is, so it replays and shrinks the same way.
    /// </summary>
    internal ulong Even(ulong bound) => Record(afresh ? random.UpTo(bound) : Replayed(bound), bound);

    /// <summary>A choice of 0 or 1, kept as <c>1/1</c> or <c>0/1</c>: drawn at random, true with chance <paramref name="chance"/>.</summary>
    internal bool Flag(double chance)
    {
        if (WrittenAhead(1) is { } ahead)
        {
            return Record(ahead, 1) == 1;
        }
        var value = afresh ? (random.Unit() < chance ? 1UL : 0UL) : Replayed(1);
        return Record(value, 1) == 1;
    }

    /// <summary>
    /// Whether a domain draws one of its edges this time: at random, with chance
    /// <paramref name="chance"/>. Unlike a flag, it's kept with itself as its bound, <c>0/0</c> or
    /// <c>1/1</c>: a replay and the shrinker read it as a flag, but turning each choice up to its
    /// bound never turns a <c>0/0</c>, so each value is run once, by the plain path.
    /// </summary>
    internal bool Edge(double chance)
    {
        var value = afresh ? (random.Unit() < chance ? 1UL : 0UL) : Replayed(1);
        return Record(value, value) == 1;
    }

    /// <summary>
    /// A choice in 0 to <paramref name="bound"/> drawn as <see cref="Even"/> draws one, but at
    /// random one of <paramref name="likely"/>, each at most the bound, with chance
    /// <paramref name="chance"/>: a range's ends, where bugs live.
    /// </summary>
    internal ulong EvenOr(ulong bound, IReadOnlyList<ulong> likely, double chance)
    {
        if (!afresh)
        {
            return Record(Replayed(bound), bound);
        }
        var value = random.Unit() < chance
            ? likely[(int)random.UpTo((ulong)(likely.Count - 1))]
            : random.UpTo(bound);
        return Record(value, bound);
    }

    /// <summary>
    /// A choice in 0 to <paramref name="bound"/> drawn as <see cref="Choice"/> draws one, but at
    /// random one of <paramref name="likely"/>, each at most the bound, with chance
    /// <paramref name="chance"/>: a character's edges.
    /// </summary>
    internal ulong ChoiceOr(ulong bound, IReadOnlyList<ulong> likely, double chance)
    {
        if (!afresh)
        {
            return Record(Replayed(bound), bound);
        }
        var value = random.Unit() < chance
            ? likely[(int)random.UpTo((ulong)(likely.Count - 1))]
            : Leaning(ref random, bound);
        return Record(value, bound);
    }

    /// <summary>
    /// A choice in 0 to <paramref name="bound"/>, the bound up to 128 bits wide, drawn as
    /// <see cref="Wider"/> draws one: at random the near end with its chance where there's one,
    /// and one of <paramref name="widths"/> one try in 16, where there are any.
    /// </summary>
    internal UInt128 Wide(UInt128 bound, (UInt128 Index, double Chance)? near, IReadOnlyList<UInt128> widths)
    {
        var limbs = WideIndices.Limbs(bound);
        var nearLimbs = near is { } end ? new Near(WideIndices.Limbs(end.Index, limbs.Length), end.Chance) : null;
        var widthLimbs = widths.Select(width => WideIndices.Limbs(width, limbs.Length)).ToList();
        return WideIndices.Number(Wider(limbs, nearLimbs, widthLimbs));
    }

    /// <summary>
    /// A choice in 0 to <paramref name="bound"/>, the bound as wide as it needs, as its 64-bit
    /// limbs, the most significant first: kept as one 64-bit choice for each (decision 87). Each
    /// choice's bound is the bound's own 64 bits at that place while every choice before it equals
    /// the bound's, else 2^64-1, so the choices' order is the index's.
    /// </summary>
    internal ulong[] Wider(ulong[] bound, Near? near, IReadOnlyList<ulong[]> widths)
    {
        ulong[] limbs;
        if (afresh)
        {
            limbs = WideIndices.AtRandom(ref random, bound, near, widths);
        }
        else if (branches is { } replay)
        {
            limbs = BranchLimbs(replay, bound);
        }
        else
        {
            limbs = ReplayedLimbs(bound.Length);
        }
        return Kept(limbs, bound);
    }

    /// <summary>The next <paramref name="count"/> choices replayed, as limbs: 0 for each past the end.</summary>
    private ulong[] ReplayedLimbs(int count)
    {
        ulong[] limbs = [.. Enumerable.Range(0, count)
            .Select(place => next + place < replayed.Count ? replayed[next + place].Value : 0)];
        next += count;
        return limbs;
    }

    /// <summary><paramref name="limbs"/> recorded, each within its own bound: the bound's limb while every one before is the bound's, else any.</summary>
    private ulong[] Kept(ulong[] limbs, ulong[] bound)
    {
        var onBound = true;
        var kept = new ulong[bound.Length];
        for (var place = 0; place < bound.Length; place++)
        {
            var limbBound = onBound ? bound[place] : ulong.MaxValue;
            kept[place] = Record(Math.Min(limbs[place], limbBound), limbBound);
            onBound = onBound && kept[place] == bound[place];
        }
        return kept;
    }

    /// <summary>
    /// The next limbs of a wide draw up to <paramref name="bound"/> from the tree of branches read
    /// back, each asked for up to its own bound: the bound's limb there while every one before it
    /// is the bound's, else any.
    /// </summary>
    private static ulong[] BranchLimbs(BranchReplay replay, ulong[] bound)
    {
        var onBound = true;
        var limbs = new ulong[bound.Length];
        for (var place = 0; place < bound.Length; place++)
        {
            limbs[place] = replay.Next(onBound ? bound[place] : ulong.MaxValue);
            onBound = onBound && limbs[place] == bound[place];
        }
        return limbs;
    }

    /// <summary>
    /// Writes <paramref name="choices"/> ahead: the flags and choices drawn next are these, each
    /// clamped to its bound, in place of fresh ones, until they run out (decision 136).
    /// </summary>
    internal void Write(IReadOnlyList<ulong> choices)
    {
        written.Clear();
        foreach (var choice in choices.Reverse())
        {
            written.Push(choice);
        }
    }

    /// <summary>
    /// At random, with chance <paramref name="chance"/>, which of <paramref name="count"/> leans
    /// the draw takes, each as likely; null on a replay. It records no choice, as a lean is only
    /// where the random draw lands: what it picks it writes as plain choices (decision 136).
    /// </summary>
    internal int? Lean(double chance, int count)
    {
        if (!afresh)
        {
            return null;
        }
        return random.Unit() < chance ? (int)random.UpTo((ulong)(count - 1)) : null;
    }

    private ulong? WrittenAhead(ulong bound) =>
        written.TryPop(out var value) ? Math.Min(value, bound) : null;

    /// <summary>The next replayed value, clamped to <paramref name="bound"/>; 0 once the choices run out. Moves past it.</summary>
    private ulong Replayed(ulong bound)
    {
        if (branches is not null)
        {
            return branches.Next(bound);
        }
        if (next >= replayed.Count)
        {
            return 0;
        }
        return Math.Min(replayed[next++].Value, bound);
    }

    private ulong Record(ulong value, ulong bound)
    {
        drawn.Add(new Choice(value, bound));
        return value;
    }

    /// <summary>The bound one time in 16; else uniform up to 3, 255 or the bound, each a third of the rest.</summary>
    private static ulong Leaning(ref SplitMix64 random, ulong bound)
    {
        var bucket = random.Next() % 16;
        if (bucket == 0)
        {
            return bound;
        }
        ulong[] most = [3, 255, ulong.MaxValue];
        return random.UpTo(Math.Min(most[(int)(bucket % 3)], bound));
    }
}
