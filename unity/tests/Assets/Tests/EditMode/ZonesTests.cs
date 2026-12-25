using NodaTime;
using NUnit.Framework;
using static Proptastic.Properties;
using static Proptastic.Regions;

namespace Proptastic.Tests
{
    /// <summary>io.proptastic.zones: region zones from NodaTime's bundled tz database, in the editor and a player.</summary>
    public class ZonesTests
    {
#if UNITY_EDITOR
        [Test]
        public void NodaTime_comes_with_its_licence_and_notice()
        {
            var plugins = System.IO.Path.GetFullPath("Packages/io.proptastic.zones/Plugins/NodaTime");
            StringAssert.Contains("Apache License", System.IO.File.ReadAllText(System.IO.Path.Combine(plugins, "LICENSE.txt")));
            StringAssert.Contains("NOTICE file", System.IO.File.ReadAllText(System.IO.Path.Combine(plugins, "NOTICE.txt")));
            StringAssert.Contains("## Third-party notices", System.IO.File.ReadAllText(System.IO.Path.GetFullPath("Packages/io.proptastic.zones/README.md")));
        }
#endif

        [Test]
        public void A_zone_shrinks_to_utc_and_is_pinned_by_name()
        {
            var failure = Assert.Throws<PropertyFailedException>(() =>
                ForAll(Zones()).Seed(1).Check(zone => Assert.That(zone, Is.Null)));
            StringAssert.Contains("shrunk counterexample: zone = UTC\n", failure.Message);
            StringAssert.Contains("pin it: .Example(DateTimeZoneProviders.Tzdb[\"UTC\"])", failure.Message);
        }

        [Test]
        public void A_zoned_times_offset_is_its_zones_then() =>
            ForAll(DateTimes().InZones(Zones())).Seed(1).Check(at =>
                Assert.That(at.Zone.GetUtcOffset(at.ToInstant()), Is.EqualTo(at.Offset)));

        [Test]
        public void A_local_time_isnt_always_one_instant_at_a_transition()
        {
            var failure = Assert.Throws<PropertyFailedException>(() =>
                ForAll(DateTimes().InZones(Zones())).Seed(1).Check(at =>
                    Assert.That(at.Zone.MapLocal(at.LocalDateTime).Count, Is.EqualTo(1))));
            StringAssert.Contains("    at = 2001-02-17T23:00-02:00[America/Sao_Paulo]\n", failure.Message);
            StringAssert.Contains(
                "    .Example(new ZonedDateTime(new LocalDateTime(2001, 2, 17, 23, 0, 0), DateTimeZoneProviders.Tzdb[\"America/Sao_Paulo\"], Offset.FromHours(-2)))",
                failure.Message);
        }
    }
}
