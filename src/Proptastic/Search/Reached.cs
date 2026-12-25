namespace Proptastic.Search;

/// <summary>
/// The edges a search's inputs have reached in the code under test, of the probes loaded: what
/// its answers count as branches reached over branches loaded.
/// </summary>
internal sealed class Reached(long loaded)
{
    private readonly bool[] seen = new bool[Probes.Size];

    /// <summary>How many probes the code under test has.</summary>
    internal long Loaded => loaded;

    /// <summary>How many edges any input has reached.</summary>
    internal int Edges { get; private set; }

    /// <summary>Whether there's code rewritten for coverage to count: without it nothing is read.</summary>
    internal bool Counting => loaded > 0;

    /// <summary>Takes in what the last input's counts reached, since <see cref="Probes.Clear"/>: how many edges no input had reached before.</summary>
    internal int Took()
    {
        if (!Counting)
        {
            return 0;
        }
        var live = Probes.Live;
        var fresh = 0;
        for (var edge = 0; edge < live.Length; edge++)
        {
            if (live[edge] != 0 && !seen[edge])
            {
                seen[edge] = true;
                fresh++;
            }
        }
        Edges += fresh;
        return fresh;
    }
}
