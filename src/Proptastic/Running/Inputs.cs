using System.Collections.Generic;
using Proptastic.Files;
using Proptastic.Random;

namespace Proptastic.Running;

/// <summary>Where each try's input comes from: the corpus's entries first, in their order, then the random stream.</summary>
internal sealed class Inputs(IReadOnlyList<Entry> entries, SplitMix64 stream)
{
    private int next;

    /// <summary>How many entries the corpus had.</summary>
    internal int Entries => entries.Count;

    /// <summary>Whether the last try's choices were a corpus entry's.</summary>
    internal bool FromEntry => next <= entries.Count && fromEntry;

    private bool fromEntry;

    /// <summary>The next try's choices: an entry's while there are any, then fresh ones.</summary>
    internal Source Next()
    {
        fromEntry = next < entries.Count;
        return fromEntry ? Source.Replay(entries[next++].Choices.Choices) : Source.Random(stream.Next());
    }
}
