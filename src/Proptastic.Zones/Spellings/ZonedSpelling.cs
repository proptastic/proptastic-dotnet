using System.Globalization;
using NodaTime;

namespace Proptastic.Report.Spellings;

/// <summary>
/// A <see cref="ZonedDateTime"/> shown as Java's <c>ZonedDateTime</c> writes it (decision 117):
/// <c>2026-10-25T01:30Z[Europe/London]</c>, <c>1910-01-01T00:00+05:41:16[Asia/Kathmandu]</c>, a
/// fixed offset's with no zone after it; and pinned as the constructor that makes it, its wall
/// time, its zone through the bundled copy and its offset, so a repeated wall time's later offset
/// is in the pin: <c>new ZonedDateTime(new LocalDateTime(2026, 10, 25, 1, 30, 0),
/// DateTimeZoneProviders.Tzdb["Europe/London"], Offset.Zero)</c>.
/// </summary>
internal sealed class ZonedSpelling : Spelling<ZonedDateTime>
{
    protected override Spelled Of(ZonedDateTime value)
    {
        var wall = ZonedDateTimes.StampOf(value.LocalDateTime).ToString() + ZoneSpelling.OffsetText(value.Offset);
        var fixedOffset = ZoneSpelling.IsFixed(value.Zone) && !ZoneSpelling.IsTzdb(value.Zone);
        return new Text(fixedOffset ? wall : $"{wall}[{Escaping.Visible(value.Zone.Id)}]");
    }

    protected override Spelled? Written(ZonedDateTime value) =>
        Shown.Written(value.Zone) is { } zone
            ? new Text($"new ZonedDateTime({Local(value.LocalDateTime)}, {zone.Flat}, {ZoneSpelling.OffsetWritten(value.Offset)})")
            : null;

    /// <summary><paramref name="local"/> as its constructor, with its part of a second added where it has one.</summary>
    private static string Local(LocalDateTime local)
    {
        var made = string.Create(
            CultureInfo.InvariantCulture, $"new LocalDateTime({local.Year}, {local.Month}, {local.Day}, {local.Hour}, {local.Minute}, {local.Second})");
        return local.NanosecondOfSecond == 0
            ? made
            : string.Create(CultureInfo.InvariantCulture, $"{made}.PlusNanoseconds({local.NanosecondOfSecond})");
    }
}
