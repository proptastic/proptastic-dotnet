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
}
