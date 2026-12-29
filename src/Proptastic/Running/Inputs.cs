using System.Collections.Generic;
using Proptastic.Choices;
using Proptastic.Files;
using Proptastic.Random;

namespace Proptastic.Running;

/// <summary>Where a try's input came from.</summary>
internal enum By
{
    /// <summary>The random stream.</summary>
    Random,

    /// <summary>A corpus entry.</summary>
    Entry,

    /// <summary>One of every value the draws can take, for <c>.Exhaustively()</c>.</summary>
    Every,

    /// <summary>A targeted change of a best-scoring try.</summary>
    Targeted,
}

/// <summary>
/// Where each try's input comes from: the corpus's entries first, in their order; then, for
/// <c>.InEveryState(…)</c>, each run the search over every state asks for; for
/// <c>.Exhaustively()</c>, every value the draws can take; else a targeted change where one is
/// given, or the random stream.
/// </summary>
internal sealed class Inputs(IReadOnlyList<Entry> entries, SplitMix64 stream, IReadOnlyList<Choice[]>? every = null, StateSearch? states = null)
{
    private int next;
    private int nextOfEvery;

    /// <summary>The corpus's entries.</summary>
    internal IReadOnlyList<Entry> Corpus => entries;

    /// <summary>How many entries the corpus had.</summary>
    internal int Entries => entries.Count;

    /// <summary>Every value the draws can take, where the property runs them all; else null.</summary>
    internal IReadOnlyList<Choice[]>? Every => every;

    /// <summary>The search over every state, where the property visits them all; else null.</summary>
    internal StateSearch? States => states;

    /// <summary>Whether every state has been visited, the entries before them, so there's nothing left to run.</summary>
    internal bool Done => states is { Done: true } && !EntryLeft;

    /// <summary>Where the last try's choices came from.</summary>
    internal By By { get; private set; }

    /// <summary>Where the last try came from as a measuring line says it: <c>corpus:</c> and the entry's hash, <c>every</c>, <c>targeted</c> or <c>random</c>.</summary>
    internal string Said => By switch
    {
        By.Entry => "corpus:" + entries[next - 1].Hash,
        By.Every => "every",
        By.Targeted => "targeted",
        _ => "random",
    };

    /// <summary>Whether the last try's choices were a corpus entry's.</summary>
    internal bool FromEntry => By == By.Entry;

    /// <summary>Whether an entry is left to run.</summary>
    internal bool EntryLeft => next < entries.Count;

    /// <summary>The next try's choices: an entry's while there are any, then the next run to a state's or every value's, else <paramref name="targeted"/> where given, else fresh ones.</summary>
    internal Source Next(Choice[]? targeted = null)
    {
        (By, var source) = next < entries.Count ? (By.Entry, Source.Replay(entries[next++].Choices.Choices))
            : states is not null ? (By.Every, Source.Stepwise(states.Next()))
            : every is not null ? (By.Every, Source.Replay(every[nextOfEvery++]))
            : targeted is not null ? (By.Targeted, Source.Replay(targeted))
            : (By.Random, Source.Random(stream.Next()));
        return source;
    }
}
