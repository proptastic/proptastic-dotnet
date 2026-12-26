using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using NodaTime;
using NodaTime.Text;
using NodaTime.TimeZones;
using Proptastic.Choices;
using Proptastic.Report;
using Xunit;
using static Proptastic.Properties;
using static Proptastic.Regions;

namespace Proptastic.Tests.Domains.Calendar;

/// <summary>
/// <c>Zones()</c> and <c>DateTimes().InZones(…)</c>, held to what Java's edition draws from the
/// same choices, as Rust's tests are (decision 91), their rules NodaTime's bundled tz database.
/// </summary>
public class ZonesTests
{
    private const string Max = "18446744073709551615";

    private static readonly LocalDateTimePattern JiffWall = LocalDateTimePattern.CreateWithInvariantCulture("uuuu-MM-dd'T'HH:mm:ss;FFFFFFFFF");

    private static DateTimeZone Zone(string name) => DateTimeZoneProviders.Tzdb[name];

    internal static Source Replay(string choices) =>
        Source.Replay([.. choices.Replace("max", Max, StringComparison.Ordinal).Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(choice => new Choice(ulong.Parse(choice, CultureInfo.InvariantCulture), ulong.MaxValue))]);

    private static (T Value, string Choices) Replayed<T>(Domain<T> domain, string choices)
    {
        var source = Replay(choices);
        var value = source.Draw(domain);
        return (value, source.Choices.Text);
    }

    /// <summary>What <paramref name="choices"/> draw from <paramref name="domain"/>, as <paramref name="shown"/> writes it, and <c> region</c> after it when a value drawn was in a region zone.</summary>
    private static string Drawn<T>(Domain<T> domain, string choices, Func<T, string> shown)
    {
        var source = Replay(choices);
        var value = source.Draw(domain);
        return shown(value) + (source.DrewRegionZones ? " region" : "");
    }

    [Fact]
    public void An_edge_in_a_repeated_hour_at_its_later_offset_is_drawn_plainly_from_that_offset()
    {
        // a second after London's clocks go back, 01:00:01 is a wall time the zone repeats, here at GMT
        var edge = Instant.FromUtc(2026, 10, 25, 1, 0, 1);
        var inLondon = InLondon(new DateTime(2026, 10, 23, 0, 0, 0), new DateTime(2026, 10, 27, 0, 0, 0));
        var sources = Enumerable.Range(0, 2_000).Select(draw => Source.Random(0x5eed + (ulong)draw))
            .Where(source => source.Draw(inLondon).ToInstant() == edge).ToList();
        Assert.NotEmpty(sources);
        Assert.All(sources, source => Assert.EndsWith(" 0 1", TextOf(source.Typed.Plain!), StringComparison.Ordinal));
        Assert.All(sources, source => Assert.Equal(edge, Source.Replay(source.Typed.Plain!).Draw(inLondon).ToInstant()));
    }

    private static string TextOf(Choice[] choices) => string.Join(' ', choices.Select(choice => choice.Value));

    internal static List<T> Sampled<T>(Domain<T> domain, ulong seed, int count)
    {
        var source = Source.Random(seed);
        return [.. Enumerable.Range(0, count).Select(_ => source.Draw(domain))];
    }

    /// <summary>
    /// How <paramref name="drawn"/> falls into <paramref name="measures"/>, each a test and Java's
    /// share of the domains catalogue (40,000 draws from <c>0x5eed</c>), each value counted by the
    /// first that holds for it: each share within a point of Java's.
    /// </summary>
    internal static void SharesHeld<T>(List<T> drawn, params (Func<T, bool> Holds, double Java)[] measures)
    {
        var counts = new int[measures.Length];
        foreach (var value in drawn)
        {
            counts[Array.FindIndex(measures, measure => measure.Holds(value))]++;
        }
        for (var at = 0; at < measures.Length; at++)
        {
            var measured = 100.0 * counts[at] / drawn.Count;
            Assert.True(Math.Abs(measured - measures[at].Java) < 1.0, $"{measured} against {measures[at].Java}");
        }
    }

    /// <summary>The date-times from <paramref name="from"/> to <paramref name="to"/>, placed in the contract's zones.</summary>
    private static ZonedDateTimes Between(DateTime from, DateTime to) => DateTimes().AtLeast(from).AtMost(to).InZones(Zones());

    /// <summary>An offset as Java's <c>ZoneOffset</c> writes it, <c>+05:45</c>, with its seconds where it has them, <c>+05:41:16</c>, but UTC's <c>+00:00</c>.</summary>
    private static string JavaOffset(Offset offset)
    {
        var seconds = offset.Seconds;
        var away = Math.Abs(seconds);
        var whole = string.Create(CultureInfo.InvariantCulture, $"{(seconds < 0 ? '-' : '+')}{away / 3_600:00}:{away / 60 % 60:00}");
        return away % 60 == 0 ? whole : string.Create(CultureInfo.InvariantCulture, $"{whole}:{away % 60:00}");
    }

    /// <summary>A zoned date-time as the goldens print it: its wall time with its seconds, as jiff writes it, its offset as Java writes it, and its zone's name.</summary>
    private static string GoldenForm(ZonedDateTime at) => $"{JiffWall.Format(at.LocalDateTime)}{JavaOffset(at.Offset)}[{at.Zone.Id}]";

    /// <summary>
    /// Whether <paramref name="at"/> is within <paramref name="width"/> of one of its zone's
    /// transitions, an instant its offset changes: after <paramref name="width"/> before it, and up
    /// to <paramref name="width"/> after it, as Rust measures it.
    /// </summary>
    internal static bool NearATransition(ZonedDateTime at, Duration width)
    {
        var (from, to) = (at.ToInstant() - width, at.ToInstant() + width);
        var before = at.Zone.GetUtcOffset(from);
        foreach (var interval in at.Zone.GetZoneIntervals(from, to + Duration.Epsilon))
        {
            if (interval.HasStart && interval.Start > from && interval.Start <= to && interval.WallOffset != before)
            {
                return true;
            }
            before = interval.WallOffset;
        }
        return false;
    }

    [Fact]
    public void The_zones_are_the_contracts_utc_first_each_from_the_bundled_database()
    {
        var listed = Contract.Contract.Section("calendar", "zones").AsArray().Select(zone => (string)zone!).ToList();
        Assert.Equal(listed, RegionZones.Names);
        var drawn = Zones().Listed;
        Assert.Equal(listed, drawn.Select(zone => zone.Id));
        Assert.All(drawn, zone => Assert.Same(DateTimeZoneProviders.Tzdb[zone.Id], zone));
        Assert.Equal(Offset.Zero, drawn[0].MaxOffset);
        Assert.Equal(Offset.Zero, drawn[0].MinOffset);
    }

    [Fact]
    public void The_edges_and_their_share_are_the_contracts()
    {
        var widths = Contract.Contract.Section("calendar", "zoneEdgeSeconds").AsArray().Select(width => (long)width!).ToList();
        Assert.Equal(widths, ZonedDateTimes.Widths);
        Assert.Equal(Proptastic.Calendar.EdgeShare, (double)Contract.Contract.Section("calendar", "edgeShare"));
    }

    [Fact]
    public void The_tzdb_is_the_bundled_copys_release()
    {
        Assert.Equal(Regions.Release(DateTimeZoneProviders.Tzdb.VersionId), Regions.Tzdb);
        Assert.Matches("^20[2-9][0-9][a-z]$", Regions.Tzdb);
        Assert.True(string.CompareOrdinal(Regions.Tzdb, "2026e") >= 0, Regions.Tzdb);
        Assert.Equal("2026f", Regions.Release("TZDB: 2026f (mapping: 49)"));
        Assert.Equal("2026f", Regions.Release("2026f"));
        Assert.Equal(Regions.Tzdb, TzDatabase.Version);
    }

    /// <summary>
    /// What Java's edition draws from the same choices, <c>java-goldens.txt</c>, as Rust holds it:
    /// each zone at the anchor and its transitions' edges, a skipped wall time moved later by the
    /// gap and a repeated one at either offset, around Apia's skipped day, Dublin's negative summer
    /// time, Lord Howe's half hour and Casablanca's Ramadan; on a grid, no edges. The four of
    /// <c>offsets</c> wait for C#'s <c>Offsets()</c>, which this edition doesn't have yet.
    /// </summary>
    [Fact]
    public void A_zoned_date_time_draws_from_its_choices_as_javas_edition_does()
    {
        var domains = GoldenDomains();
        var (checkedCount, waiting) = (0, 0);
        foreach (var (group, choices, java) in Goldens("tests/Proptastic.Tests/Domains/Calendar/zones-java-goldens.txt"))
        {
            if (group == "offsets")
            {
                waiting++;
                continue;
            }
            var csharp = group == "zones by choice"
                ? Drawn(Zones(), choices[1..], zone => Shown.Of(zone).Flat)
                : Drawn(domains.GetValueOrDefault(group, DateTimes().InZones(Zones())), choices[1..], GoldenForm);
            Assert.Equal((group, choices, java), (group, choices, csharp));
            checkedCount++;
        }
        Assert.Equal((310, 4), (checkedCount, waiting));
    }

    /// <summary>The domain each group of Java's goldens draws from, by its name; the rest draw any zoned date-time.</summary>
    private static Dictionary<string, ZonedDateTimes> GoldenDomains()
    {
        var domains = new Dictionary<string, ZonedDateTimes>
        {
            ["apia"] = Between(new DateTime(2011, 12, 1), new DateTime(2012, 1, 31)),
            ["dublin 2026"] = Between(new DateTime(2026, 3, 1), new DateTime(2026, 11, 30)),
            ["casablanca 2019"] = Between(new DateTime(2019, 4, 1), new DateTime(2019, 6, 30)),
            ["grid"] = DateTimes().Every(TimeSpan.FromHours(1)).InZones(Zones()),
            ["elements london"] = DateTimes().InZones(Elements(Zone("Europe/London"))),
        };
        foreach (var same in (string[])["lord howe 2026", "new york 2026", "london 2026"])
        {
            domains[same] = domains["dublin 2026"];
        }
        return domains;
    }

    /// <summary>Each golden of the file at <paramref name="path"/>: its group, the <c>== </c> line above it, its choices and what Java drew.</summary>
    private static IEnumerable<(string Group, string Choices, string Java)> Goldens(string path)
    {
        var group = "";
        foreach (var line in File.ReadAllLines(Contract.Contract.PathOf(path)))
        {
            if (line.StartsWith("== ", StringComparison.Ordinal))
            {
                group = line[3..];
            }
            else if (line.StartsWith('[') && line.Split("] => ") is [var choices, var java])
            {
                yield return (group, choices, java);
            }
        }
    }

    /// <summary>London's clocks going forward in 2026, and its edges: a second, an hour and a day either side.</summary>
    private static readonly Instant SpringForward = Instant.FromUtc(2026, 3, 29, 1, 0);

    private static Instant[] SpringEdges() =>
        [.. new long[] { -1, 1, -3_600, 3_600, -86_400, 86_400 }.Select(width => SpringForward.Plus(Duration.FromSeconds(width)))];

    private static ZonedDateTimes InLondon(DateTime from, DateTime to) =>
        DateTimes().AtLeast(from).AtMost(to).InZones(Elements(Zone("Europe/London")));

    [Fact]
    public void Every_edge_of_a_transition_is_drawn_where_the_range_holds_them_all_to_its_ends()
    {
        // the range runs from the edge a day before to the edge a day after, each wall time exactly
        var drawn = Sampled(InLondon(new DateTime(2026, 3, 28, 1, 0, 0), new DateTime(2026, 3, 30, 2, 0, 0)), 0x5eed, 3_000)
            .Select(at => at.ToInstant()).ToHashSet();
        Assert.All(SpringEdges(), edge => Assert.Contains(edge, drawn));
    }

    [Theory]
    [InlineData("2026-03-28T01:00:01", "2026-03-31T00:00:00")]
    [InlineData("2026-03-27T00:00:00", "2026-03-30T01:00:00")]
    public void A_transition_whose_edges_the_range_cuts_off_draws_none_of_them(string start, string end)
    {
        // either end cuts off an edge a day from it, inside the day the range starts or ends on
        var (from, to) = (LocalDateTimePattern.ExtendedIso.Parse(start).Value, LocalDateTimePattern.ExtendedIso.Parse(end).Value);
        var drawn = Sampled(InLondon(from.ToDateTimeUnspecified(), to.ToDateTimeUnspecified()), 0x5eed, 1_000);
        Assert.DoesNotContain(drawn, at => SpringEdges().Contains(at.ToInstant()));
    }

    [Fact]
    public void Zoned_date_times_refuse_a_null_as_any_other_domain_does()
    {
        Assert.Throws<ArgumentNullException>(() => ((DateTimes)null!).InZones(Zones()));
        Assert.Throws<ArgumentNullException>(() => DateTimes().InZones(null!));
        Assert.Throws<ArgumentNullException>(() => DateTimes().InZones(Zones()).Draw(null!));
    }

    [Fact]
    public void A_wall_time_a_zone_repeats_takes_the_later_offset_as_a_choice()
    {
        var repeated = new DateTime(2026, 10, 25, 1, 30, 0);
        var inLondon = DateTimes().AtLeast(repeated).AtMost(repeated).InZones(Elements(Zone("Europe/London")));
        var offsets = Sampled(inLondon, 0x5eed, 50).Select(at => at.Offset).ToHashSet();
        Assert.Equal([Offset.Zero, Offset.FromHours(1)], offsets.Order());
    }

    [Fact]
    public void A_zone_is_pinned_through_the_bundled_copy_and_shown_by_its_name()
    {
        var london = Zone("Europe/London");
        Assert.Equal("DateTimeZoneProviders.Tzdb[\"Europe/London\"]", Shown.Written(london)?.Flat);
        Assert.Equal("Europe/London", Shown.Of(london).Flat);
        Assert.Equal("DateTimeZoneProviders.Tzdb[\"UTC\"]", Shown.Written(Zone("UTC"))?.Flat);
        Assert.Equal("UTC", Shown.Of(Zone("UTC")).Flat);
        Assert.Equal("DateTimeZone.Utc", Shown.Written(DateTimeZone.Utc)?.Flat);
        Assert.Equal("Z", Shown.Of(DateTimeZone.Utc).Flat);
        var fixedZone = DateTimeZone.ForOffset(Offset.FromHours(5));
        Assert.Equal("DateTimeZone.ForOffset(Offset.FromHours(5))", Shown.Written(fixedZone)?.Flat);
        Assert.Equal("+05:00", Shown.Of(fixedZone).Flat);
        var fromTimeZoneInfo = BclDateTimeZone.FromTimeZoneInfo(TimeZoneInfo.Utc);
        Assert.Null(Shown.Written(fromTimeZoneInfo));
        Assert.Equal(fromTimeZoneInfo.Id, Shown.Of(fromTimeZoneInfo).Flat);
    }

    [Theory]
    [InlineData(18_000, "+05:00")]
    [InlineData(-18_000, "-05:00")]
    [InlineData(-12_600, "-03:30")]
    [InlineData(-1_800, "-00:30")]
    [InlineData(20_476, "+05:41:16")]
    [InlineData(-20_476, "-05:41:16")]
    public void A_fixed_zone_is_shown_as_its_offset_east_or_west(int seconds, string shown) =>
        Assert.Equal(shown, Shown.Of(DateTimeZone.ForOffset(Offset.FromSeconds(seconds))).Flat);

    [Theory]
    [InlineData(0, "Offset.Zero")]
    [InlineData(3_600, "Offset.FromHours(1)")]
    [InlineData(-18_000, "Offset.FromHours(-5)")]
    [InlineData(20_700, "Offset.FromHoursAndMinutes(5, 45)")]
    [InlineData(-12_600, "Offset.FromHoursAndMinutes(-3, -30)")]
    [InlineData(-1_800, "Offset.FromHoursAndMinutes(0, -30)")]
    [InlineData(20_476, "Offset.FromSeconds(20476)")]
    public void An_offset_is_written_as_the_call_that_makes_it(int seconds, string written)
    {
        Assert.Equal(written, Proptastic.Report.Spellings.ZoneSpelling.OffsetWritten(Offset.FromSeconds(seconds)));
    }

    /// <summary>A pin's text makes the value it was written from, and a pin at the later offset of a repeated wall time replays at it, as Java's <c>.withLaterOffsetAtOverlap()</c> does.</summary>
    [Fact]
    public void A_pin_at_the_later_offset_of_a_repeated_wall_time_replays_at_it()
    {
        var wall = new LocalDateTime(2026, 10, 25, 1, 30, 0);
        var later = new ZonedDateTime(wall, Zone("Europe/London"), Offset.Zero);
        var earlier = new ZonedDateTime(wall, Zone("Europe/London"), Offset.FromHours(1));
        Assert.Equal(
            "new ZonedDateTime(new LocalDateTime(2026, 10, 25, 1, 30, 0), DateTimeZoneProviders.Tzdb[\"Europe/London\"], Offset.Zero)",
            Shown.Written(later)?.Flat);
        Assert.Equal("2026-10-25T01:30Z[Europe/London]", Shown.Of(later).Flat);
        Assert.Equal("2026-10-25T01:30+01:00[Europe/London]", Shown.Of(earlier).Flat);
        var seen = new List<Offset>();
        ForAll(DateTimes().InZones(Zones())).Tries(0).Example(later).Example(earlier).Check(at => seen.Add(at.Offset));
        Assert.Equal([Offset.Zero, Offset.FromHours(1)], seen);
    }

    [Fact]
    public void A_zoned_value_in_a_fixed_offset_is_shown_with_no_zone_and_pinned_by_its_offset()
    {
        var fixedZone = DateTimeZone.ForOffset(Offset.FromHoursAndMinutes(5, 30));
        var at = new LocalDateTime(2026, 1, 1, 0, 0, 0).PlusNanoseconds(7).InZoneStrictly(fixedZone);
        Assert.Equal("2026-01-01T00:00:00.000000007+05:30", Shown.Of(at).Flat);
        Assert.Equal(
            "new ZonedDateTime(new LocalDateTime(2026, 1, 1, 0, 0, 0).PlusNanoseconds(7), DateTimeZone.ForOffset(Offset.FromHoursAndMinutes(5, 30)), Offset.FromHoursAndMinutes(5, 30))",
            Shown.Written(at)?.Flat);
        var inUtc = new LocalDateTime(2026, 1, 1, 0, 0, 0).InZoneStrictly(Zone("UTC"));
        Assert.Equal("2026-01-01T00:00Z[UTC]", Shown.Of(inUtc).Flat);
        Assert.Equal(
            "new ZonedDateTime(new LocalDateTime(2026, 1, 1, 0, 0, 0), DateTimeZoneProviders.Tzdb[\"UTC\"], Offset.Zero)",
            Shown.Written(inUtc)?.Flat);
        Assert.Null(Shown.Written(new LocalDateTime(2026, 1, 1, 0, 0, 0).InZoneLeniently(BclDateTimeZone.FromTimeZoneInfo(TimeZoneInfo.Utc))));
    }

    /// <summary>A zoned value in a region zone is shown as Java's <c>ZonedDateTime</c> writes it (decision 117), UTC's offset <c>Z</c> and a local mean time's with its seconds.</summary>
    [Fact]
    public void A_zoned_value_in_a_region_zone_is_shown_as_java_writes_it()
    {
        Assert.Equal("2026-01-01T00:00Z[Europe/London]", Shown.Of(new LocalDateTime(2026, 1, 1, 0, 0).InZoneStrictly(Zone("Europe/London"))).Flat);
        Assert.Equal(
            "2026-07-01T09:30:15+01:00[Europe/London]", Shown.Of(new LocalDateTime(2026, 7, 1, 9, 30, 15).InZoneStrictly(Zone("Europe/London"))).Flat);
        var meanTime = new LocalDateTime(1910, 1, 1, 0, 0).InZoneStrictly(Zone("Asia/Kathmandu"));
        Assert.Equal("1910-01-01T00:00+05:41:16[Asia/Kathmandu]", Shown.Of(meanTime).Flat);
        Assert.Equal(
            "new ZonedDateTime(new LocalDateTime(1910, 1, 1, 0, 0, 0), DateTimeZoneProviders.Tzdb[\"Asia/Kathmandu\"], Offset.FromSeconds(20476))",
            Shown.Written(meanTime)?.Flat);
    }

    /// <summary>
    /// A pin the bundled copy can't resolve throws, saying which: a zone it has no rules for, and
    /// a wall time at an offset its zone never has there.
    /// </summary>
    [Fact]
    public void A_pin_the_bundled_copy_cant_resolve_says_which()
    {
        var unnamed = Assert.Throws<DateTimeZoneNotFoundException>(() => DateTimeZoneProviders.Tzdb["Europe/Atlantis"]);
        Assert.Contains("Europe/Atlantis", unnamed.Message, StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => new ZonedDateTime(new LocalDateTime(2026, 10, 25, 1, 30, 0), Zone("Europe/London"), Offset.FromHours(5)));
    }

    /// <summary>
    /// NodaTime's <c>Equals</c> on zoned values is Java's: the date-time, the offset and the zone,
    /// so the same instant in two zones isn't equal, where jiff's <c>==</c> (Rust's R46) compares
    /// the instant alone.
    /// </summary>
    [Fact]
    public void The_same_instant_in_two_zones_isnt_equal_as_in_java()
    {
        var instant = Instant.FromUnixTimeSeconds(1_800_000_000);
        var london = instant.InZone(Zone("Europe/London"));
        var tokyo = instant.InZone(Zone("Asia/Tokyo"));
        Assert.Equal(london.ToInstant(), tokyo.ToInstant());
        Assert.NotEqual(london, tokyo);
    }

    [Fact]
    public void A_zone_says_its_place_in_the_list()
    {
        var listed = Zones();
        Assert.Equal([0UL], listed.PlainChoices(Zone("UTC")));
        Assert.Equal([11UL], listed.PlainChoices(Zone("Africa/Casablanca")));
        Assert.Null(listed.PlainChoices(Zone("Asia/Tokyo")));
        Assert.Null(listed.PlainChoices(DateTimeZone.Utc));
    }

    /// <summary>
    /// Java's edition's shares of <c>zones()</c> over 40,000 draws from <c>0x5eed</c>, with Sao
    /// Paulo the thirteenth (decision 153), as Rust holds them: UTC 12.6%, a zone not a whole hour
    /// from UTC 19.2%, the rest 68.2%.
    /// </summary>
    [Fact]
    public void A_zones_shares_are_javas()
    {
        string[] notWhole = ["America/St_Johns", "Pacific/Chatham", "Asia/Kolkata", "Asia/Kathmandu"];
        SharesHeld(Sampled(Zones(), 0x5eed, 40_000), (zone => zone.Id == "UTC", 12.6), (zone => notWhole.Contains(zone.Id), 19.2), (_ => true, 68.2));
    }

    /// <summary>
    /// Java's edition's shares of <c>dateTimes().inZones(zones())</c> over 40,000 draws from
    /// <c>0x5eed</c>: the later offset of a repeated hour 1.4%, another within a day of a
    /// transition 13.4%, any other 85.2%.
    /// </summary>
    [Fact]
    public void A_zoned_date_times_shares_are_javas()
    {
        static bool Later(ZonedDateTime at) => at.Zone.MapLocal(at.LocalDateTime).First().ToInstant() != at.ToInstant();
        SharesHeld(
            Sampled(DateTimes().InZones(Zones()), 0x5eed, 40_000), (Later, 1.4), (at => NearATransition(at, Duration.FromHours(24)), 13.4), (_ => true, 85.2));
    }

    /// <summary>
    /// A transition where only the name or the summer-time flag changes isn't one: NodaTime lists
    /// London's of 27 October 1968, when British Standard Time began at the summer's offset, and
    /// Java's rules don't, so autumn 1968 has no edge in London, and no edge's choice is drawn.
    /// </summary>
    [Fact]
    public void A_transition_is_an_instant_the_offset_changes()
    {
        var london = Zone("Europe/London");
        var listed = london.GetZoneIntervals(Instant.FromUtc(1968, 10, 26, 0, 0), Instant.FromUtc(1968, 12, 31, 0, 0)).Skip(1).First();
        Assert.Equal((Instant.FromUtc(1968, 10, 26, 23, 0), Offset.FromHours(1)), (listed.Start, listed.WallOffset));
        var autumn1968 = Between(new DateTime(1968, 9, 1), new DateTime(1968, 12, 31));
        // The high bound's own day first, at its one second, its tick's nanoseconds plain, then
        // London: no edge's choice after it.
        Assert.Equal("0/0 0/121 0/0 0/1 1/12", Replayed(autumn1968, "0 0 0 0 1 1 0 0").Choices);
    }

    /// <summary>Decision 153: Sao Paulo, the thirteenth zone, had days with no midnight, as its summer time began at it: 8 October 2000 went from 23:59:59 to 01:00.</summary>
    [Fact]
    public void Sao_paulo_had_days_with_no_midnight()
    {
        Assert.Equal("America/Sao_Paulo", RegionZones.Names[12]);
        var midnight = new LocalDateTime(2000, 10, 8, 0, 0);
        Assert.Equal(0, Zone("America/Sao_Paulo").MapLocal(midnight).Count);
        var start = Replayed(DateTimes().AtLeast(new DateTime(2000, 10, 8)).AtMost(new DateTime(2000, 10, 8)).InZones(Elements(Zone("America/Sao_Paulo"))), "").Value;
        Assert.Equal(new LocalDateTime(2000, 10, 8, 1, 0), start.LocalDateTime);
    }

    [Fact]
    public void A_range_past_9999_12_25_is_refused_as_no_zoned_date_time_holds_it()
    {
        Assert.Equal(
            "proptastic: DateTimes().AtLeast(9999-01-01T00:00).InZones(…) reaches days a zoned date-time can't hold with its zone's offset: it draws from 9999-01-01T00:00 to 9999-12-31T23:59:59.999999999.\n"
            + "Bound it by 9999-12-25, as in .AtMost(new DateTime(9999, 12, 25, 0, 0, 0)).",
            Assert.Throws<ArgumentException>(() => DateTimes().AtLeast(new DateTime(9999, 1, 1)).InZones(Zones())).Message);
        var last = DateTimes().AtLeast(new DateTime(9999, 12, 25)).AtMost(new DateTime(9999, 12, 25)).InZones(Zones());
        Assert.Equal(new LocalDateTime(9999, 12, 25, 0, 0), Replayed(last, "0 0 0 0 1").Value.LocalDateTime);
        var first = DateTimes().AtMost(new DateTime(1, 1, 1)).InZones(Zones());
        Assert.Equal(new LocalDateTime(1, 1, 1, 0, 0), Replayed(first, "0 0 0 0 12").Value.LocalDateTime);
    }

    [Fact]
    public void Its_shape_names_the_date_times_and_the_zones()
    {
        Assert.Equal("DateTimes().Every(01:00:00).InZones(Zones())", DateTimes().Every(TimeSpan.FromHours(1)).InZones(Zones()).Shape);
    }
}
