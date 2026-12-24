using System.Collections.Generic;
using System.Linq;
using NodaTime;

namespace Proptastic;

/// <summary>Region zones: made by <c>Zones()</c>. One of thirteen, UTC first.</summary>
public sealed class RegionZones : Domain<DateTimeZone>
{
    /// <summary>
    /// The zones, as the contract's <c>calendar.zones</c> lists them: UTC; zones whose summer and
    /// winter offsets differ by an hour, half an hour, or where standard time is the summer's
    /// (Dublin); zones that aren't a whole hour from UTC; zones whose rules changed lately (Mexico
    /// City, Apia, Casablanca); and a zone where some days had no midnight, as summer time began at
    /// it (Sao Paulo, decision 153).
    /// </summary>
    internal static readonly IReadOnlyList<string> Names =
    [
        "UTC", "Europe/London", "America/New_York", "Europe/Dublin", "Australia/Lord_Howe", "America/St_Johns",
        "Pacific/Chatham", "Asia/Kolkata", "Asia/Kathmandu", "America/Mexico_City", "Pacific/Apia",
        "Africa/Casablanca", "America/Sao_Paulo",
    ];

    internal RegionZones() => Listed = [.. Names.Select(name => DateTimeZoneProviders.Tzdb[name])];

    /// <summary>The zones, each from the bundled copy of the tz database.</summary>
    internal IReadOnlyList<DateTimeZone> Listed { get; }

    internal override string Shape => "Zones()";

    /// <summary>One of the list, the first the simplest.</summary>
    public override DateTimeZone Draw(Source source)
    {
        var zone = Listed[(int)source.Choice((ulong)Listed.Count - 1)];
        if (ZonedDateTimes.IsRegion(zone))
        {
            source.DrewRegionZone();
        }
        return zone;
    }

    /// <summary>Its place in the list.</summary>
    internal override IReadOnlyList<ulong>? PlainChoices(DateTimeZone value)
    {
        for (var place = 0; place < Listed.Count; place++)
        {
            if (ReferenceEquals(Listed[place], value))
            {
                return [(ulong)place];
            }
        }
        return null;
    }
}
