using System.Collections.Generic;

namespace Proptastic.Running;

/// <summary>
/// The tries each rejecter discarded over a run, as a failure names it: <c>Assume</c>, a test
/// framework's assumption, or <c>a filter</c> for every filter. The one that discarded the most is
/// what a run that gives up names; of two that discarded as many, the first by name, in ordinal
/// order, as every edition breaks the tie.
/// </summary>
internal sealed class Discards
{
    private readonly Dictionary<string, int> counts = [];

    /// <summary>The rejecter that discarded the most so far, and how many it discarded; null before any.</summary>
    internal (string By, int Count)? Most { get; private set; }

    /// <summary>What a failure names <paramref name="by"/> as: itself where it's an assumption, else <c>a filter</c>.</summary>
    internal static string Named(string? by) =>
        by is Rejection.Assumed || Assumptions.Names(by) ? by! : "a filter";

    /// <summary>A try <paramref name="by"/> discarded, counted.</summary>
    internal void Add(string? by)
    {
        var named = Named(by);
        var count = counts[named] = counts.GetValueOrDefault(named) + 1;
        if (Most is not { } most || count > most.Count || (count == most.Count && string.CompareOrdinal(named, most.By) < 0))
        {
            Most = (named, count);
        }
    }
}
