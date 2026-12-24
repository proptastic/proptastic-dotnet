using System;
using System.Globalization;

namespace Proptastic.Report.Spellings;

/// <summary>
/// A <see cref="DateTime"/> as ISO 8601 writes it, the way Java's <c>LocalDateTime</c> does,
/// <c>2001-01-01T09:30</c>, and pinned as the constructor that makes it:
/// <c>new DateTime(2001, 1, 1, 9, 30, 0)</c>, with milliseconds and microseconds where it has them,
/// or its ticks where it has a part of a microsecond.
/// </summary>
internal sealed class DateTimeSpelling : Spelling<DateTime>
{
    protected override Spelled Of(DateTime value) => new Text(Stamp.Of(value.Ticks).ToString());

    protected override Spelled Written(DateTime value) => new Text($"new DateTime({Parts(value)})");

    /// <summary>The constructor's arguments that make <paramref name="value"/>'s ticks.</summary>
    internal static string Parts(DateTime value) => value switch
    {
        _ when value.Ticks % 10 != 0 => value.Ticks.ToString(CultureInfo.InvariantCulture),
        { Microsecond: not 0 } => Joined(value, value.Millisecond, value.Microsecond),
        { Millisecond: not 0 } => Joined(value, value.Millisecond),
        _ => Joined(value),
    };

    private static string Joined(DateTime value, params int[] fraction) =>
        string.Join(", ", (int[])[value.Year, value.Month, value.Day, value.Hour, value.Minute, value.Second, .. fraction]);
}

/// <summary>
/// A <see cref="DateTimeOffset"/> as Java's <c>Instant</c> writes it, in UTC,
/// <c>2001-01-01T00:00:00Z</c>, and pinned as the constructor that makes the same instant at
/// +00:00: <c>new DateTimeOffset(2001, 1, 1, 0, 0, 0, TimeSpan.Zero)</c>.
/// </summary>
internal sealed class InstantSpelling : Spelling<DateTimeOffset>
{
    protected override Spelled Of(DateTimeOffset value) => new Text(Stamp.Of(value.UtcTicks).Instant());

    protected override Spelled Written(DateTimeOffset value) =>
        new Text($"new DateTimeOffset({DateTimeSpelling.Parts(value.UtcDateTime)}, TimeSpan.Zero)");
}
