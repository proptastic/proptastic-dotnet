using System;
using System.IO;
using System.Linq;
using NodaTime;
using Proptastic.Running;
using Proptastic.Tests.Isolation;
using Xunit;
using static Proptastic.Properties;
using static Proptastic.Regions;

namespace Proptastic.Tests.Domains.Calendar;

/// <summary>
/// Failures in region zones: how they shrink, as Java's edition shrinks them from the same
/// choices, how they're pinned, and the tz database they name (decision 91).
/// </summary>
public class ZonesRunTests
{
    private const string Max = "18446744073709551615";

    private static DateTimeZone London => DateTimeZoneProviders.Tzdb["Europe/London"];

    private static string[] SavedFiles() => Directory.GetFiles(Path.Combine(Settings.Said("PROPTASTIC_DIR")!, "counterexamples"));

    /// <summary>The fact <paramref name="key"/> of <paramref name="message"/>, aligned or stacked, without a draw's name.</summary>
    private static string Fact(string message, string key)
    {
        var lines = message.Split('\n');
        var at = Array.FindIndex(lines, line => line.TrimStart().StartsWith(key + ":", StringComparison.Ordinal));
        Assert.True(at >= 0, message);
        var value = lines[at].TrimStart()[(key.Length + 1)..].Trim();
        value = value.Length > 0 ? value : lines[at + 1].Trim();
        return value.Split(" = ", 2) is [_, var named] && key.EndsWith("counterexample", StringComparison.Ordinal) ? named : value;
    }

    /// <summary>
    /// The failure of a property over <paramref name="domain"/> that fails when
    /// <paramref name="fails"/> says, from 0x5eed: from a counterexample saved with
    /// <paramref name="saved"/>'s choices, where there are some, so it's shrunk from there
    /// whatever the random tries draw.
    /// </summary>
    private static string Failure<T>(Domain<T> domain, string? saved, Func<T, bool> fails)
    {
        using var own = OwnFoldersAttribute.Fresh();
        const string Property = "A_zones_property";
        if (saved is not null)
        {
            Assert.Throws<PropertyFailedException>(() => ForAll(domain).Seed(1).Tries(1).Check(_ => Assert.Fail("planted"), Property));
            var file = Assert.Single(SavedFiles());
            var choices = string.Join(' ', saved.Split(' ').Select(choice => $"{choice}/{Max}"));
            File.WriteAllLines(file, [.. File.ReadAllLines(file).Select(line => line.StartsWith("choices=", StringComparison.Ordinal) ? "choices=" + choices : line)]);
        }
        var message = Assert.Throws<PropertyFailedException>(
            () => ForAll(domain).Seed(0x5eed).Tries(2_000).Check(at => Assert.False(fails(at)), Property)).Message;
        Assert.True(saved is null || message.Contains("failed on its saved counterexample", StringComparison.Ordinal), message);
        return message;
    }

    /// <summary>Whether <paramref name="at"/> is a second before one of its zone's transitions.</summary>
    private static bool ASecondBeforeATransition(ZonedDateTime at) =>
        at.Zone.GetZoneInterval(at.ToInstant()).End == at.ToInstant() + Duration.FromSeconds(1);

    /// <summary>
    /// A failure found at an edge shrinks as Java's edition shrinks it from the same choices, as
    /// Rust's does: among the edges, then the wall times around them. From London's transition
    /// nearest 2001-01-01, 2000-10-29T01:00Z, a failure an hour either side causes goes on to the
    /// earliest wall time within the hour, 01:00 BST; from one further out, every edition stops at
    /// the transition of 25 March 2001, as no single step from its wall times reaches October's.
    /// </summary>
    [Theory]
    [InlineData("0 0 0 0 0 1 0 0", "2000-10-29T01:00+01:00", false)]
    [InlineData("0 0 0 0 0 1 1 0", "2001-03-25T00:00Z", false)]
    [InlineData("0 0 0 0 0 1 5 0", "2001-03-25T00:00Z", false)]
    [InlineData("0 0 0 0 0 1 5 0", "2001-03-25T00:59:59Z", true)]
    [InlineData("7 9 3 1 0 1 200 0", "2000-10-29T01:59:59+01:00", true)]
    public void A_failure_at_a_transitions_edge_shrinks_as_javas_edition_shrinks_it(string found, string java, bool aSecondBefore)
    {
        Func<ZonedDateTime, bool> fails = aSecondBefore
            ? ASecondBeforeATransition
            : at => ZonesTests.NearATransition(at, Duration.FromHours(1));
        var message = Failure(DateTimes().InZones(Elements(London)), found, fails);
        Assert.Equal($"{java}[Europe/London]", Fact(message, "shrunk counterexample"));
    }

    [Fact]
    public void A_repeated_wall_time_shrinks_to_its_earlier_offset_and_a_pin_at_the_later_says_so()
    {
        var repeated = new DateTime(2026, 10, 25, 1, 30, 0);
        var inLondon = DateTimes().AtLeast(repeated).AtMost(repeated).InZones(Elements(London));
        Assert.Equal("2026-10-25T01:30+01:00[Europe/London]", Fact(Failure(inLondon, null, _ => true), "shrunk counterexample"));
        var later = Failure(inLondon, null, at => at.Offset == Offset.Zero);
        Assert.Equal("2026-10-25T01:30Z[Europe/London]", Fact(later, "shrunk counterexample"));
        Assert.Equal(
            ".Example(new ZonedDateTime(new LocalDateTime(2026, 10, 25, 1, 30, 0), DateTimeZoneProviders.Tzdb[\"Europe/London\"], Offset.Zero))",
            Fact(later, "pin it"));
    }

    [Fact]
    public void A_failure_in_any_zone_shrinks_to_utc_and_pins_it()
    {
        var message = Failure(Zones(), null, _ => true);
        Assert.Equal("UTC", Fact(message, "shrunk counterexample"));
        Assert.Equal(".Example(DateTimeZoneProviders.Tzdb[\"UTC\"])", Fact(message, "pin it"));
        Assert.DoesNotContain("tzdb:", message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_failure_in_a_region_zone_names_the_tzdb_and_a_replay_under_another_says_so()
    {
        string Run() => Assert.Throws<PropertyFailedException>(
            () => ForAll(DateTimes().InZones(Zones())).Seed(1).Check(at => Assert.False(ZonedDateTimes.IsRegion(at.Zone)), "In_a_region_zone")).Message;
        var failure = Run();
        // The pin line is wide, so the facts stack: the tzdb between the counterexample and the pin.
        Assert.Contains(
            $"  shrunk counterexample:\n    at = 2001-01-01T00:00Z[Europe/London]\n  tzdb:\n    {Tzdb}\n  pin it:\n", failure, StringComparison.Ordinal);
        var file = Assert.Single(SavedFiles());
        var text = File.ReadAllText(file);
        Assert.EndsWith($"\ntzdb={Tzdb}\n", text, StringComparison.Ordinal);
        Assert.DoesNotContain("! saved under", Run(), StringComparison.Ordinal);
        File.WriteAllText(file, text.Replace($"tzdb={Tzdb}", "tzdb=1999z", StringComparison.Ordinal));
        Assert.Contains(
            $"\n  ! saved under tzdb 1999z, replayed under {Tzdb}: a zone's rules may have changed, and with them the value its choices draw",
            Run(),
            StringComparison.Ordinal);
    }

    [Fact]
    public void A_failure_in_a_fixed_offset_names_no_tzdb()
    {
        var fixedZone = DateTimeZone.ForOffset(Offset.FromHours(5));
        var failure = Assert.Throws<PropertyFailedException>(
            () => ForAll(DateTimes().InZones(Elements(fixedZone))).Seed(1).Check(_ => Assert.Fail("any"))).Message;
        Assert.DoesNotContain("tzdb:", failure, StringComparison.Ordinal);
        Assert.DoesNotContain("tzdb=", File.ReadAllText(Assert.Single(SavedFiles())), StringComparison.Ordinal);
    }
}
