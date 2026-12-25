// The laws page's code: tasks ordered by priority, and identifiers equal whatever their case.
namespace Patterns;

/// <summary>Tasks in a queue, the most urgent first.</summary>
public static class Tasks
{
    // snippet: by-priority
    /// <summary>
    /// Lower priorities first: the difference says which is smaller.
    /// </summary>
    public static readonly IComparer<int> ByPriority =
        Comparer<int>.Create((one, other) => one - other);
    // end snippet
}

// snippet: identifier
/// <summary>An ASCII identifier, the same whatever its letters' case.</summary>
public sealed record Identifier(string Text)
{
    public bool Equals(Identifier? other) =>
        string.Equals(other?.Text, Text, StringComparison.OrdinalIgnoreCase);

    /// <summary>A hash of the text, the same on every run.</summary>
    public override int GetHashCode() =>
        Text.Aggregate(0, (hash, letter) => 31 * hash + letter);
}
// end snippet
