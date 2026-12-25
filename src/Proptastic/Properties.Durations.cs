namespace Proptastic;

// Lengths of time.
public static partial class Properties
{
    /// <summary>
    /// Signed lengths of time, within 73,414 days either way unless bounded, edges at zero, a tick,
    /// a second, a day, 23 and 25 hours. A failure shrinks toward zero.
    /// </summary>
    /// <returns>The lengths.</returns>
    /// <example>
    /// <code>
    /// ForAll(Durations())
    ///     .Check(length => Assert.Equal(length, -(-length)));
    /// </code>
    /// </example>
    public static Durations Durations() => Proptastic.Durations.All();
}
