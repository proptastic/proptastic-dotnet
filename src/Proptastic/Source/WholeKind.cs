using System;

namespace Proptastic;

/// <summary>
/// What drew a choice that is a whole-number domain's own value, <c>Integers()</c>'s of any type,
/// in one choice: the type, and the keys of its least and most values and of 0 (decision 216). A
/// number drawn as a part of another value, a byte string's byte or a decimal's digits, has none,
/// nor has a character drawn as a number.
/// </summary>
/// <param name="Type">The integer type drawn: <c>int</c> and <c>long</c> are two, as are <c>long</c> and <c>nint</c>.</param>
/// <param name="Least">The key of the least value in range.</param>
/// <param name="Most">The key of the most value in range.</param>
/// <param name="Zero">The key of 0 in the type.</param>
internal sealed record WholeKind(Type Type, UInt128 Least, UInt128 Most, UInt128 Zero)
{
    /// <summary>Whether no value in range is below 0, so the choice counts up from the least.</summary>
    private bool FromTheLeast => Least >= Zero;

    /// <summary>
    /// Whether an amount moves between a choice of this kind and one of <paramref name="other"/>,
    /// as between two drawn under one bound (decision 202): they're one type, with one most value,
    /// and neither range goes below 0, so a step in either choice is a step in its value and the
    /// sum is kept.
    /// </summary>
    internal bool MovesWith(WholeKind other) =>
        Type == other.Type && Most == other.Most && FromTheLeast && other.FromTheLeast;
}
