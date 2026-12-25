namespace Proptastic;

// Times of day.
public static partial class Properties
{
    /// <summary>
    /// Times of day, whole seconds mostly and fractions sometimes, about one try in five where
    /// 12- and 24-hour clocks and rounding break: midnight, noon, 12:59:59, the last tick. A failure
    /// shrinks toward midnight.
    /// </summary>
    /// <returns>The times.</returns>
    /// <example>
    /// <code>
    /// ForAll(Times())
    ///     .Check(time => Assert.Equal(time, TimeOnly.FromTimeSpan(time.ToTimeSpan())));
    /// </code>
    /// </example>
    public static Times Times() => Proptastic.Times.All();
}
