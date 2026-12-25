using System;
using System.Collections.Generic;
using System.Threading;

namespace Proptastic.Running;

/// <summary>
/// What the words called inside a check said about the try it's running: each label
/// <see cref="Properties.Classify"/> gave, and whether it held. The run sets one for each try,
/// and the words find it through the async flow, so a check that awaits keeps it.
/// </summary>
internal sealed class Trying
{
    private static readonly AsyncLocal<Trying?> Now = new();

    /// <summary>The try running in this flow; null outside a check.</summary>
    internal static Trying? Current => Now.Value;

    /// <summary>Each label this try gave, in the order first given, and whether any call for it held.</summary>
    internal OrderedDictionary<string, bool> Labels { get; } = new();

    /// <summary>Each share <see cref="Properties.Require"/> asked for, its label and percent, in the order asked.</summary>
    internal List<(string Label, double Percent)> Required { get; } = [];

    /// <summary>Asks that <paramref name="percent"/> of tries hold <paramref name="label"/>, and counts this try under it where <paramref name="held"/>.</summary>
    internal void Require(double percent, bool held, string label)
    {
        Classify(held, label);
        Required.Add((label, percent));
    }

    /// <summary>Each score <see cref="Properties.Target(double, string)"/> gave, by label, the most it said for each.</summary>
    internal OrderedDictionary<string, double> Targets { get; } = new();

    /// <summary>Scores this try <paramref name="score"/> under <paramref name="label"/>, where that's more than it said before.</summary>
    internal void Target(double score, string label) =>
        Targets[label] = Targets.TryGetValue(label, out var before) ? Math.Max(before, score) : score;

    /// <summary>Counts this try under <paramref name="label"/> where <paramref name="held"/>, or where any call before did.</summary>
    internal void Classify(bool held, string label) => Labels[label] = held || (Labels.TryGetValue(label, out var before) && before);

    /// <summary>Runs <paramref name="body"/> as this try, and the try before it after.</summary>
    internal void During(Action body)
    {
        var outer = Now.Value;
        Now.Value = this;
        try
        {
            body();
        }
        finally
        {
            Now.Value = outer;
        }
    }
}

/// <summary>What <see cref="Properties.Classify"/> counted over a run's tries: each label, in the order first given, and the tries it held on.</summary>
internal sealed class Classified
{
    internal OrderedDictionary<string, int> Counts { get; } = new();

    /// <summary>The sizes the same tries drew, for the <c>sizes</c> table under the counts (decision 100).</summary>
    internal SizeTally Sizes { get; } = new();

    /// <summary>Counts the labels <paramref name="trying"/> gave.</summary>
    internal void Add(Trying trying)
    {
        foreach (var (label, held) in trying.Labels)
        {
            Counts[label] = (Counts.TryGetValue(label, out var before) ? before : 0) + (held ? 1 : 0);
        }
    }
}
