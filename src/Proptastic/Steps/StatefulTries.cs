using System;

namespace Proptastic.Stateful;

/// <summary>
/// How many tries a stateful property makes when its chain doesn't say (decision 185): a bug
/// needs a few steps in an order, and the tries it needs grow about in step with the steps there
/// are to pick from.
/// </summary>
internal static class StatefulTries
{
    /// <summary>The tries for each step there is to pick.</summary>
    internal const int ForEachStep = 500;

    /// <summary>The fewest, however few steps there are to pick from.</summary>
    internal const int Fewest = 1_000;

    /// <summary>The tries for <paramref name="steps"/> steps to pick from: 500 each, and at least 1,000.</summary>
    internal static int ByDefault(int steps) => Math.Max(Fewest, ForEachStep * steps);
}
