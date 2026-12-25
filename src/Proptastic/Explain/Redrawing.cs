using System;
using System.Collections.Generic;
using Proptastic.Choices;
using Proptastic.Random;
using Proptastic.Report;

namespace Proptastic.Explain;

/// <summary>How a try with parts drawn afresh came out.</summary>
internal enum Came
{
    /// <summary>A filter rejected it, so it isn't counted.</summary>
    Rejected,

    /// <summary>It passed, or failed another way.</summary>
    Passed,

    /// <summary>It failed as the shrunk input did.</summary>
    Failed,
}

/// <summary>A try's outcome, and where it failed as the shrunk input did, each draw as the failure prints it.</summary>
internal sealed record Outcome(Came Came, IReadOnlyList<Spelled> Forms)
{
    internal static readonly Outcome Rejected = new(Came.Rejected, []);

    internal static readonly Outcome Passed = new(Came.Passed, []);
}

/// <summary>
/// What the explain phase draws afresh from: the property's try on a source, the shrunk input's
/// choices, the run's seed its streams are keyed on, and how many times it draws each afresh,
/// <c>PROPTASTIC_REDRAWS</c>.
/// </summary>
internal sealed record Redrawing(Func<Source, Outcome> Attempt, IReadOnlyList<Choice> Shrunk, ulong Seed, int Redraws)
{
    /// <summary>
    /// The draws a source makes, each as the failure prints it, the check not run; null where a
    /// filter rejected them. Asks what's beside a part makes of its item (decision 217); where it's
    /// not given, nothing is drawn, so every part that changes an item is kept.
    /// </summary>
    internal Func<Source, IReadOnlyList<Spelled>?> Drawn { get; init; } = _ => null;

    /// <summary>One try of the property on the shrunk input with each of <paramref name="holes"/> drawn afresh.</summary>
    internal Outcome Tried(IEnumerable<Hole> holes) => Attempt(Source.Holed(Shrunk, holes));

    /// <summary>The stream keyed on the run's seed and <paramref name="key"/>, then <paramref name="place"/>.</summary>
    internal SplitMix64 Stream(ulong key, int place) => new(unchecked(Streams.Mixed(Seed ^ key) + (ulong)place));

    /// <summary>Whether <paramref name="counted"/> tries are enough to say anything: at least half of the redraws.</summary>
    internal bool Enough(int counted) => counted >= (Redraws + 1) / 2;

    /// <summary>The seed of try <paramref name="at"/> of a draw or a part drawn afresh: none first, for its simplest value, then the stream's.</summary>
    internal static ulong? SeedAt(int at, ref SplitMix64 stream) => at > 0 ? stream.Next() : null;
}
