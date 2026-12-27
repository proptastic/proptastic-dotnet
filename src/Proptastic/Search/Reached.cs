using System;

namespace Proptastic.Search;

/// <summary>
/// What a search's inputs have reached in the code under test, of the probes loaded (decision
/// 69): for each edge of the coverage map, which of eight buckets its hit count has fallen in, 1,
/// 2, 3, 4 to 7, 8 to 15, 16 to 31, 32 to 127 and 128 or more. An edge at a bucket is a feature;
/// an input that reaches one no input before it did is worth keeping. What a search says it
/// reached, of the probes loaded, is the probes its inputs passed, each a branch.
/// </summary>
internal sealed class Reached(long loaded)
{
    /// <summary>Each edge's buckets reached, a bit each.</summary>
    private readonly byte[] seen = new byte[Probes.Size];

    /// <summary>Each probe passed, by its id's place.</summary>
    private readonly bool[] passed = new bool[Probes.Size];

    /// <summary>How many probes the code under test has.</summary>
    internal long Loaded => loaded;

    /// <summary>How many edges any input has reached.</summary>
    internal int Edges { get; private set; }

    /// <summary>How many probes any input has passed: the branches reached, of those <see cref="Loaded"/>.</summary>
    internal int Branches { get; private set; }

    /// <summary>How many features, an edge at a bucket, any input has reached.</summary>
    internal int Features { get; private set; }

    /// <summary>Whether there's code rewritten for coverage to count: without it nothing is read.</summary>
    internal bool Counting => loaded > 0;

    /// <summary>Takes in what the last input's counts reached, since <see cref="Probes.Clear"/>: how many features no input had reached before.</summary>
    internal int Took()
    {
        if (!Counting)
        {
            return 0;
        }
        // most of the map is 0 after an input: each scan skips to the next place that isn't
        CountPassed();
        var live = Probes.Live;
        var fresh = 0;
        for (var edge = live.IndexOfAnyExcept((byte)0); edge >= 0; edge = Next(live, edge))
        {
            var bit = (byte)(1 << Bucket(live[edge]));
            if ((seen[edge] & bit) == 0)
            {
                Edges += seen[edge] == 0 ? 1 : 0;
                seen[edge] |= bit;
                fresh++;
            }
        }
        Features += fresh;
        return fresh;
    }

    /// <summary>Counts each probe the last input passed that no input had passed before.</summary>
    private void CountPassed()
    {
        var passing = Probes.Reached;
        for (var place = passing.IndexOf(true); place >= 0; place = Next(passing, place))
        {
            if (!passed[place])
            {
                passed[place] = true;
                Branches++;
            }
        }
    }

    /// <summary>The next probe passed after <paramref name="place"/>; -1 where none is.</summary>
    private static int Next(ReadOnlySpan<bool> places, int place)
    {
        var after = places[(place + 1)..].IndexOf(true);
        return after < 0 ? -1 : place + 1 + after;
    }

    /// <summary>The next place after <paramref name="edge"/> whose count isn't 0; -1 where none is.</summary>
    private static int Next(ReadOnlySpan<byte> counts, int edge)
    {
        var after = counts[(edge + 1)..].IndexOfAnyExcept((byte)0);
        return after < 0 ? -1 : edge + 1 + after;
    }

    /// <summary>The bucket <paramref name="hits"/> falls in: 0 for one hit to 7 for 128 or more.</summary>
    internal static int Bucket(int hits) => hits switch
    {
        <= 3 => hits - 1,
        < 8 => 3,
        < 16 => 4,
        < 32 => 5,
        < 128 => 6,
        _ => 7,
    };
}
