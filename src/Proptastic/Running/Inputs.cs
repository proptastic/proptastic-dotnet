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

    /// <summary>Whether an entry is left to run.</summary>
    internal bool EntryLeft => next < entries.Count;

    /// <summary>Whether the last try's choices were a targeted change of a best try.</summary>
    internal bool Targeted { get; private set; }

    /// <summary>The next try's choices: an entry's while there are any, then <paramref name="targeted"/> where given, else fresh ones.</summary>
    internal Source Next(Proptastic.Choices.Choice[]? targeted = null)
    {
        fromEntry = next < entries.Count;
        Targeted = !fromEntry && targeted is not null;
        return fromEntry ? Source.Replay(entries[next++].Choices.Choices)
            : targeted is not null ? Source.Replay(targeted)
            : Source.Random(stream.Next());
    }
}
