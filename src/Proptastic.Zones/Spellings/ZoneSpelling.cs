using System;
using System.Collections.Frozen;
using System.Globalization;
using NodaTime;

namespace Proptastic.Report.Spellings;

/// <summary>
/// A <see cref="DateTimeZone"/> shown by its name, <c>Europe/London</c>, or a fixed offset's by the
/// offset, as Java's <c>ZoneOffset</c> writes it, <c>+05:30</c>, <c>Z</c>; and pinned through the
/// bundled copy of the tz database it was drawn from, <c>DateTimeZoneProviders.Tzdb["Europe/London"]</c>
/// (decision 168), or as the offset it is, <c>DateTimeZone.ForOffset(Offset.FromHours(5))</c>.
/// </summary>
internal sealed class ZoneSpelling : Spelling<DateTimeZone>
{
    protected override Spelled Of(DateTimeZone value) =>
        new Text(IsTzdb(value) || !IsFixed(value) ? Escaping.Visible(value.Id) : OffsetText(value.MaxOffset));

    protected override Spelled? Written(DateTimeZone value) => value switch
    {
        _ when IsTzdb(value) => new Text($"DateTimeZoneProviders.Tzdb[{Escaping.Quoted(value.Id)}]"),
        _ when ReferenceEquals(value, DateTimeZone.Utc) => new Text("DateTimeZone.Utc"),
        _ when IsFixed(value) => new Text($"DateTimeZone.ForOffset({OffsetWritten(value.MaxOffset)})"),
        _ => null,
    };

    /// <summary>The names of the bundled copy's zones, which leave out the fixed offsets NodaTime also gives by name, <c>UTC+05</c>.</summary>
    private static readonly FrozenSet<string> Named = DateTimeZoneProviders.Tzdb.Ids.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>Whether <paramref name="zone"/> is the bundled copy's zone of its name, which a pin names it by.</summary>
    internal static bool IsTzdb(DateTimeZone zone) =>
        Named.Contains(zone.Id) && ReferenceEquals(DateTimeZoneProviders.Tzdb[zone.Id], zone);

    /// <summary>
    /// Whether <paramref name="zone"/> is NodaTime's fixed offset, of the type
    /// <c>DateTimeZone.ForOffset</c> makes, which NodaTime keeps internal: not a zone of the
    /// system's whose offset happens not to change.
    /// </summary>
    internal static bool IsFixed(DateTimeZone zone) => zone.GetType() == DateTimeZone.Utc.GetType();

    /// <summary><paramref name="offset"/> as Java's <c>ZoneOffset</c> writes it: <c>Z</c>, <c>+05:45</c>, or <c>+05:41:16</c> with its seconds.</summary>
    internal static string OffsetText(Offset offset)
    {
        var seconds = offset.Seconds;
        if (seconds == 0)
        {
            return "Z";
        }
        var away = Math.Abs(seconds);
        var whole = string.Create(CultureInfo.InvariantCulture, $"{(seconds < 0 ? '-' : '+')}{away / 3_600:00}:{away / 60 % 60:00}");
        return away % 60 == 0 ? whole : string.Create(CultureInfo.InvariantCulture, $"{whole}:{away % 60:00}");
    }

    /// <summary>
    /// <paramref name="offset"/> as C# makes it: <c>Offset.Zero</c>, <c>Offset.FromHours(1)</c>,
    /// <c>Offset.FromHoursAndMinutes(-3, -30)</c>, or <c>Offset.FromSeconds(20476)</c>.
    /// </summary>
    internal static string OffsetWritten(Offset offset)
    {
        var seconds = offset.Seconds;
        return (seconds % 3_600, seconds % 60) switch
        {
            _ when seconds == 0 => "Offset.Zero",
            (0, _) => string.Create(CultureInfo.InvariantCulture, $"Offset.FromHours({seconds / 3_600})"),
            (_, 0) => string.Create(CultureInfo.InvariantCulture, $"Offset.FromHoursAndMinutes({seconds / 3_600}, {seconds / 60 % 60})"),
            _ => string.Create(CultureInfo.InvariantCulture, $"Offset.FromSeconds({seconds})"),
        };
    }
}
