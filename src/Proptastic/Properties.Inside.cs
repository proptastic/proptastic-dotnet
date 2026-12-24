using System;
using Proptastic.Running;

namespace Proptastic;

/// <summary>The words called inside a check, about the try it's running.</summary>
public static partial class Properties
{
    /// <summary>
    /// Skips this try unless <paramref name="condition"/> holds: the try is discarded, as a
    /// filter's is, and never fails. A run that discards more than 10 tries for each it was asked
    /// for gives up, so draw values that hold where most don't.
    /// <c>ForAll(Integers(), Integers()).Check((a, b) => { Assume(b != 0); Assert.Equal(a, a / b * b + a % b); })</c>.
    /// </summary>
    /// <param name="condition">What this try's input must meet to be checked.</param>
    public static void Assume(bool condition)
    {
        if (!condition)
        {
            throw new Rejection(Rejection.Assumed);
        }
    }

    /// <summary>
    /// Counts this try under <paramref name="label"/> where <paramref name="condition"/> holds,
    /// for the table a failure prints under it, and a pass prints when
    /// <c>PROPTASTIC_STATISTICS</c> is on: <c>Classify(xs.Count == 0, "empty")</c>. Outside a
    /// check it does nothing.
    /// </summary>
    /// <param name="condition">Whether this try counts under the label.</param>
    /// <param name="label">What the table calls the tries it holds on.</param>
    public static void Classify(bool condition, string label)
    {
        ArgumentNullException.ThrowIfNull(label);
        Trying.Current?.Classify(condition, label);
    }
}
