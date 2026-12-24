using System.Collections.Generic;
using Proptastic.Choices;
using Proptastic.Random;
using Proptastic.Running;

namespace Proptastic.Search;

/// <summary>
/// What a coverage-guided search tries next (decision 69), a port of Java's: the inputs the last
/// search kept first, then each input a kept one's choices changed, the newer kept inputs likelier,
/// and one in sixteen, or every one before any is kept, drawn afresh, so the search keeps the
/// random tries' reach. An input is kept when it reaches a feature none before it reached, whether
/// a filter let it through or not, so the search climbs into the code.
/// </summary>
internal sealed class Guide(Splittable random, IReadOnlyList<Choice[]> from)
{
    /// <summary>One input in sixteen is drawn afresh.</summary>
    private const int Fresh = 16;

    private readonly List<Choice[]> kept = [];

    /// <summary>How many features each kept input was the first to reach, in the order they were kept.</summary>
    private readonly List<int> reached = [];

    private int replayed;

    private long tries;

    /// <summary>The inputs kept, in the order they were.</summary>
    internal IReadOnlyList<Choice[]> Kept => kept;

    /// <summary>How many features each of <see cref="Kept"/> was the first to reach.</summary>
    internal IReadOnlyList<int> FirstReached => reached;

    /// <summary>The next input's choices; null for one drawn afresh.</summary>
    internal Choice[]? Next()
    {
        if (replayed < from.Count)
        {
            return from[replayed++];
        }
        if (kept.Count == 0 || tries % Fresh == 0)
        {
            return null;
        }
        // the newer an input, the likelier: what was kept last is where the search last got further
        var skew = random.NextDouble();
        var at = kept.Count - 1 - (int)(kept.Count * skew * skew);
        return Mutations.Mutated(random, kept[at], kept);
    }

    /// <summary>Takes in a try that drew <paramref name="drawn"/> and was the first to reach <paramref name="features"/> features: kept if it reached any.</summary>
    internal void Took(Choice[] drawn, int features)
    {
        tries++;
        if (features > 0)
        {
            kept.Add(drawn);
            reached.Add(features);
        }
    }
}
