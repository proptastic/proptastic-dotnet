using System;
using NodaTime;

namespace Proptastic;

/// <summary>
/// Region zones, whose offsets change, as NodaTime's <see cref="DateTimeZone"/>: <see cref="Zones"/>
/// draws them from a list of thirteen, UTC first, so a counterexample shrinks toward UTC; in
/// <c>DateTimes().InZones(Zones())</c>, a zone's transitions are edges. <c>using static
/// Proptastic.Regions;</c> brings both in, from the package <c>Proptastic.Zones</c>.
/// <para>
/// The rules always come from NodaTime's bundled copy of the tz database,
/// <see cref="DateTimeZoneProviders.Tzdb"/>, never the system's: so the version a failure names, in
/// its <c>tzdb</c> fact and its counterexample file's <c>tzdb=</c> line, is the copy its zones were
/// drawn from, and the NodaTime version the project locks pins it. An update that moves NodaTime may
/// change the values a seed draws in a region zone, as a JDK update does in Java. A counterexample
/// saved under one version and replayed under another says so.
/// </para>
/// <para>
/// A pin names a zone through the same bundled copy, <c>DateTimeZoneProviders.Tzdb["Europe/London"]</c>,
/// and a zoned value by its wall time, its zone and its offset, so a repeated wall time's later
/// offset is in the pin. <c>InZones</c> is provisional: how a wall time a region zone skips or
/// repeats is drawn may change in a minor release.
/// </para>
/// </summary>
public static class Regions
{
    /// <summary>Lets the core name the tz database a failure drew from.</summary>
    static Regions() => TzDatabase.Version = Tzdb;

    /// <summary>
    /// The version of the tz database the zones' rules come from, such as <c>2026f</c>: the bundled
    /// copy of the NodaTime the project resolves, 3.3.7 or later, its
    /// <see cref="IDateTimeZoneProvider.VersionId"/> trimmed to the release.
    /// </summary>
    public static string Tzdb { get; } = Release(DateTimeZoneProviders.Tzdb.VersionId);

    /// <summary>
    /// Region zones from a list of thirteen, the contract's <c>calendar.zones</c>, UTC first, so a
    /// counterexample shrinks toward UTC: zones with summer time an hour, half an hour, or, as
    /// Dublin's rules say, the winter's way round; zones that aren't a whole hour from UTC; and
    /// zones whose rules changed lately. Their rules are NodaTime's bundled copy of the tz database.
    /// In <c>DateTimes().InZones(Zones())</c>, a zone's transitions are edges, and a failure names
    /// the database's version.
    /// </summary>
    /// <returns>The zones.</returns>
    /// <example>
    /// <code>
    /// ForAll(Zones())
    ///     .Check(zone => Assert.Same(zone, DateTimeZoneProviders.Tzdb[zone.Id]));
    /// </code>
    /// </example>
    public static RegionZones Zones() => new();

    /// <summary>
    /// Each date-time placed in a zone drawn from <paramref name="zones"/>, after it, a NodaTime
    /// <see cref="ZonedDateTime"/>: <c>DateTimes().InZones(Zones())</c>, whose transitions are
    /// edges. A wall time the zone skips moves later by the gap; one it repeats takes the earlier
    /// offset, or the later as a choice. Provisional: how a skipped or repeated wall time is drawn
    /// may change in a minor release.
    /// </summary>
    /// <param name="dateTimes">The date-times.</param>
    /// <param name="zones">The zones they're placed in.</param>
    /// <returns>The zoned date-times.</returns>
    /// <example>
    /// <code>
    /// ForAll(DateTimes().InZones(Zones()))
    ///     .Check(zoned => Assert.Equal(zoned, zoned.ToInstant().InZone(zoned.Zone)));
    /// </code>
    /// </example>
    public static ZonedDateTimes InZones(this DateTimes dateTimes, Domain<DateTimeZone> zones)
    {
        ArgumentNullException.ThrowIfNull(dateTimes);
        ArgumentNullException.ThrowIfNull(zones);
        return new(dateTimes.Stamps, zones);
    }

    /// <summary><c>2026f</c> from NodaTime's <c>TZDB: 2026f (mapping: 49)</c>.</summary>
    internal static string Release(string versionId)
    {
        var said = versionId.StartsWith("TZDB: ", StringComparison.Ordinal) ? versionId["TZDB: ".Length..] : versionId;
        var space = said.IndexOf(' ', StringComparison.Ordinal);
        return space < 0 ? said : said[..space];
    }
}
