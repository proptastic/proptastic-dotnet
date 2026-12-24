using System;
using System.Collections.Generic;
using System.Linq;
using Proptastic.Choices;

namespace Proptastic;

/// <summary>What a candidate drew, and whether it failed the same way. One that failed otherwise passed.</summary>
/// <param name="Failed">Whether it failed the same way.</param>
/// <param name="Drawn">What it drew, where the test can say: null where it can't.</param>
internal sealed record Ran(bool Failed, Typed? Drawn)
{
    internal static Ran Failing(Typed drawn) => new(true, drawn);

    internal static Ran Passing(Typed? drawn = null) => new(false, drawn);
}

/// <summary>What shrinking found, how many times a candidate was kept on the way, and how many runs it took.</summary>
internal sealed record Shrunk(Typed Choices, int Steps, int Runs)
{
    /// <summary>What <paramref name="next"/> found from here, and what both cost.</summary>
    internal Shrunk Then(Shrunk next) => new(next.Choices, Steps + next.Steps, Runs + next.Runs);
}

/// <summary>Choice sequences told apart by their choices, as the shrinker's tried set needs.</summary>
internal sealed class ChoicesComparer : IEqualityComparer<Choice[]>
{
    internal static readonly ChoicesComparer Instance = new();

    public bool Equals(Choice[]? first, Choice[]? second) =>
        ReferenceEquals(first, second) || (first is not null && second is not null && first.AsSpan().SequenceEqual(second));

    public int GetHashCode(Choice[] choices)
    {
        var hash = new HashCode();
        foreach (var choice in choices)
        {
            hash.Add(choice);
        }
        return hash.ToHashCode();
    }
}

/// <summary>Choices as lists: taking some out, and changing one.</summary>
internal static class ChoiceLists
{
    /// <summary><paramref name="choices"/> less the <paramref name="count"/> from <paramref name="at"/>.</summary>
    internal static Choice[] Without(IReadOnlyList<Choice> choices, int at, int count) =>
        [.. choices.Take(at), .. choices.Skip(at + count)];

    /// <summary><paramref name="choices"/> with the value at <paramref name="at"/> made <paramref name="value"/>, its bound kept.</summary>
    internal static Choice[] With(IReadOnlyList<Choice> choices, int at, ulong value)
    {
        Choice[] changed = [.. choices];
        changed[at] = changed[at] with { Value = value };
        return changed;
    }
}
