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
    /// </summary>
    /// <param name="condition">What this try's input must meet to be checked.</param>
    /// <example>
    /// <code>
    /// var small = Integers().AtLeast(-1000).AtMost(1000);
    /// ForAll(small, small).Check((a, b) =>
    /// {
    ///     Assume(b != 0);
    ///     Assert.Equal(a, a / b * b + a % b);
    /// });
    /// </code>
    /// </example>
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
    /// <example>
    /// <code>
    /// ForAll(Lists(Integers())).Check(xs =>
    /// {
    ///     Classify(xs.Count == 0, "empty");
    ///     Assert.Equal(xs.Count, xs.Order().Count());
    /// });
    /// </code>
    /// </example>
    public static void Classify(bool condition, string label)
    {
        ArgumentNullException.ThrowIfNull(label);
        Trying.Current?.Classify(condition, label);
    }

    /// <summary>
    /// Counts this try under <paramref name="label"/> where <paramref name="condition"/> holds, as
    /// <see cref="Classify"/> does, and asks that at least <paramref name="percent"/> of tries
    /// hold it: <c>Require(10, basket.Count >= 20, "a full basket")</c>. The run fails only once
    /// its tries make sure the share is below nine tenths of that, and draws more tries, up to 64
    /// times as many, while they don't; a label still unsure then is said to be incomplete.
    /// </summary>
    /// <param name="percent">The share of tries asked for, above 0 and at most 100.</param>
    /// <param name="condition">Whether this try counts under the label.</param>
    /// <param name="label">What the share is of.</param>
    /// <example>
    /// <code>
    /// ForAll(Lists(Integers())).Check(basket =>
    /// {
    ///     Require(10, basket.Count >= 2, "two or more");
    ///     Assert.Equal(basket.Count, basket.Order().Count());
    /// });
    /// </code>
    /// </example>
    public static void Require(double percent, bool condition, string label)
    {
        ArgumentNullException.ThrowIfNull(label);
        if (!(percent is > 0 and <= 100))
        {
            throw new ArgumentOutOfRangeException(nameof(percent), percent, "Require needs a percent above 0 and at most 100");
        }
        Trying.Current?.Require(percent, condition, label);
    }

    /// <summary>
    /// Scores this try, for the run to climb toward higher scores: <c>Target(basket.Total)</c>.
    /// After the first quarter of the tries, each changes one of the best-scoring tries so far,
    /// or joins two, keeping what scores higher, so a failure random tries rarely reach, at the
    /// top of the score, is reached. Outside a check it does nothing.
    /// </summary>
    /// <param name="score">How near this try is to what's sought: higher is nearer. Not NaN.</param>
    /// <example>
    /// <code>
    /// ForAll(Lists(Integers().AtLeast(0).AtMost(100))).Check(basket =>
    /// {
    ///     Target(basket.Count);
    ///     Assert.Equal(basket.Count, basket.Order().Count());
    /// });
    /// </code>
    /// </example>
    public static void Target(double score) => Target(score, "");

    /// <summary>Scores this try, as <see cref="Target(double)"/> does, for one of several scores a property climbs, each by its label.</summary>
    /// <param name="score">How near this try is to what's sought: higher is nearer. Not NaN.</param>
    /// <param name="label">Which score it is.</param>
    public static void Target(double score, string label)
    {
        ArgumentNullException.ThrowIfNull(label);
        if (double.IsNaN(score))
        {
            throw new ArgumentException("Target needs a score, not NaN", nameof(score));
        }
        Trying.Current?.Target(score, label);
    }

    /// <summary>Scores this try, as <see cref="Target(double)"/> does, with a whole number, such as a total in cents.</summary>
    /// <param name="score">How near this try is to what's sought: higher is nearer.</param>
    public static void Target(long score) => Target((double)score, "");

    /// <summary>Scores this try with a whole number, as <see cref="Target(double, string)"/> does.</summary>
    /// <param name="score">How near this try is to what's sought: higher is nearer.</param>
    /// <param name="label">Which score it is.</param>
    public static void Target(long score, string label) => Target((double)score, label);
}
