namespace Proptastic;

// Dates and times together, with no zone and in UTC.
public static partial class Properties
{
    /// <summary>
    /// A date and a time of day with no zone, as <see cref="System.DateTime"/> of an unspecified
    /// kind: a date as <c>Dates()</c> draws it, then a time on it. A failure shrinks toward
    /// 2001-01-01T00:00.
    /// </summary>
    /// <returns>The date-times.</returns>
    /// <example>
    /// <code>
    /// var invariant = CultureInfo.InvariantCulture;
    /// var kept = DateTimeStyles.RoundtripKind;
    /// ForAll(DateTimes())
    ///     .Check(at => Assert.Equal(at, DateTime.Parse(at.ToString("O"), invariant, kept)));
    /// </code>
    /// </example>
    public static DateTimes DateTimes() => Proptastic.DateTimes.All();

    /// <summary>
    /// Moments, in UTC, in the dates' window, as <see cref="System.DateTimeOffset"/> at +00:00. A
    /// failure shrinks toward 2001-01-01T00:00:00Z.
    /// </summary>
    /// <returns>The instants.</returns>
    /// <example>
    /// <code>
    /// ForAll(Instants())
    ///     .Check(at => Assert.Equal(TimeSpan.Zero, at.Offset));
    /// </code>
    /// </example>
    public static Instants Instants() => Proptastic.Instants.All();
}
