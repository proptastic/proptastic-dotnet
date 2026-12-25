// The dates guide: the leap day, business days, settlement, a clock, zones and serials; each
// failure the guide shows, captured.
using NodaTime;
using Proptastic;
using Proptastic.Docs.Support;
using Xunit;
using static Proptastic.Properties;
using static Proptastic.Regions;

namespace Desk;

public static class Desks
{
    // snippet: holidays
    /// <summary>
    /// The desk's holidays in 2025: a fixed past year, which can't go stale.
    /// </summary>
    public static readonly HashSet<DateOnly> Holidays2025 =
    [
        new(2025, 1, 1),
        new(2025, 1, 20),
        new(2025, 2, 17),
        new(2025, 5, 26),
        new(2025, 6, 19),
        new(2025, 7, 4),
        new(2025, 9, 1),
        new(2025, 10, 13),
        new(2025, 11, 11),
        new(2025, 11, 27),
        new(2025, 12, 25),
    ];

    public static readonly BusinessCalendar Desk =
        new(new HashSet<DayOfWeek> { DayOfWeek.Saturday, DayOfWeek.Sunday },
            Holidays2025);
    // end snippet

    // snippet: days-in-2025
    public static Dates DaysIn2025()
    {
        var first = new DateOnly(2025, 1, 1);
        var last = new DateOnly(2025, 12, 31);
        return Dates().AtLeast(first).AtMost(last);
    }

    public static Dates BusinessDays() =>
        DaysIn2025()
            .Excluding(DayOfWeek.Saturday, DayOfWeek.Sunday)
            .Excluding([.. Holidays2025]);
    // end snippet

    // snippet: stopwatch
    /// <summary>Times a run by adding up the clock's ticks.</summary>
    public static TimeSpan Elapsed(List<TimeSpan> ticks)
    {
        var now = TimeSpan.Zero;
        foreach (var tick in ticks)
        {
            now += tick;
        }
        return now;
    }
    // end snippet

    // snippet: an-hour-later
    /// <summary>
    /// The reminder for a meeting: an hour after it starts, on the wall clock.
    /// </summary>
    public static ZonedDateTime AnHourLater(ZonedDateTime start)
    {
        var wall = start.LocalDateTime.PlusHours(1);
        return wall.InZoneLeniently(start.Zone);
    }
    // end snippet
}

public class DatesTests
{
    private static BusinessCalendar Desk => Desks.Desk;

    [Fact]
    public void TheFixIsAddYears()
    {
        ForAll(Dates()).Check(issued =>
        {
            var expires = Certificates.ValidToFixed(issued);
            Assert.Equal(issued.AddYears(1), expires);
        });
    }

    // snippet: adjusting
    [Fact]
    public void AnAdjustedDayIsABusinessDayInItsMonth()
    {
        ForAll(Desks.DaysIn2025()).Check(day =>
        {
            var adjusted = Desk.ModifiedFollowing(day);
            Assert.True(Desk.IsBusinessDay(adjusted));
            Assert.Equal(day.Month, adjusted.Month);
            Assert.Equal(adjusted, Desk.ModifiedFollowing(adjusted));
        });
    }
    // end snippet

    // snippet: counting
    [Fact]
    public void CountingAndSteppingAgree()
    {
        ForAll(Desks.BusinessDays(), Integers().AtLeast(-20).AtMost(20))
            .Check((day, steps) =>
            {
                var later = Desk.PlusBusinessDays(day, steps);
                Assert.Equal(steps, Desk.BusinessDaysBetween(day, later));
                Assert.Equal(-steps, Desk.BusinessDaysBetween(later, day));
            });
    }

    [Fact]
    public void SteppingFurtherNeverLandsSooner()
    {
        var steps = Integers().AtLeast(0).AtMost(20);
        ForAll(Desks.BusinessDays(), steps, steps)
            .Check((day, some, more) =>
            {
                var sooner = Desk.PlusBusinessDays(day, some);
                var later = Desk.PlusBusinessDays(day, some + more);
                Assert.True(later >= sooner, "stepping further landed sooner");
            });
    }
    // end snippet

    // snippet: settlement
    static DateOnly Settle(DateOnly trade) => Desk.PlusBusinessDays(trade, 1);

    [Fact]
    public void ATradeSettlesOnTheNextBusinessDay()
    {
        ForAll(Desks.BusinessDays().AtLeast(new DateOnly(2025, 5, 28)))
            .Check(trade =>
            {
                var settles = Settle(trade);
                Assert.True(Desk.IsBusinessDay(settles));
                Assert.Equal(1, Desk.BusinessDaysBetween(trade, settles));
            });
    }
    // end snippet

    // snippet: serial-round-trip
    static DateTimes ToTheMillisecond()
    {
        var first = new DateTime(1904, 1, 1);
        return DateTimes().AtLeast(first).Every(TimeSpan.FromMilliseconds(1));
    }

    [Fact]
    public void ACellsDateRoundTrips()
    {
        var systems = Elements(DateSystem.Excel1900, DateSystem.Excel1904);
        ForAll(ToTheMillisecond(), systems)
            .Check((time, system) =>
            {
                var serial = Cells.ToSerial(time, system);
                Assert.Equal(time, Cells.FromSerial(serial, system));
            });
    }
    // end snippet
}

[FailsOnPurpose("dates")]
public class DateFailures
{
    private static BusinessCalendar Desk => Desks.Desk;

    // snippet: a-year-on
    [Fact]
    public void ACertificateIsValidForAYear()
    {
        ForAll(Dates()).Tries(1_000).Check(issued =>
        {
            var expires = Certificates.ValidTo(issued);
            Assert.Equal(issued.AddYears(1), expires);
        });
    }
    // end snippet

    // snippet: plus-months
    [Fact]
    public void AMonthOnAndBackIsTheSameDay()
    {
        ForAll(Dates()).Check(day =>
        {
            var back = day.AddMonths(1).AddMonths(-1);
            Assert.Equal(day, back);
        });
    }
    // end snippet

    // snippet: there-and-back
    [Fact]
    public void SteppingThereAndBackReturns()
    {
        var weekends = Desks.DaysIn2025().On(DayOfWeek.Saturday, DayOfWeek.Sunday);
        ForAll(weekends, Integers().AtLeast(1).AtMost(5))
            .Check((day, steps) =>
            {
                var there = Desk.PlusBusinessDays(day, steps);
                Assert.Equal(day, Desk.PlusBusinessDays(there, -steps));
            });
    }
    // end snippet

    // snippet: clock-backwards
    [Fact]
    public void ARunNeverTakesLessThanNothing()
    {
        var second = TimeSpan.FromSeconds(1);
        var ticks = Durations().AtLeast(-second).AtMost(second);
        ForAll(Lists(ticks).OfSize(AtMost(10))).Check(readings =>
        {
            var took = Desks.Elapsed(readings);
            Assert.True(took >= TimeSpan.Zero, $"the run took {took}");
        });
    }
    // end snippet

    // snippet: an-hour-later-test
    [Fact]
    public void AReminderComesAnHourAfterTheStart()
    {
        ForAll(DateTimes().InZones(Zones())).Check(start =>
        {
            var waited = Desks.AnHourLater(start) - start;
            Assert.Equal(Duration.FromHours(1), waited);
        });
    }
    // end snippet

    // snippet: serial-nanoseconds
    [Fact]
    public void ACellsDateRoundTripsToTheTick()
    {
        ForAll(DateTimes().AtLeast(new DateTime(1904, 1, 1))).Check(time =>
        {
            var serial = Cells.ToSerial(time, DateSystem.Excel1900);
            Assert.Equal(time, Cells.FromSerial(serial, DateSystem.Excel1900));
        });
    }
    // end snippet

    // snippet: importing-cells
    [Fact]
    public void AnImportedCellExportsAsItWas()
    {
        ForAll(Dates().InSerials(Serial.Excel1900)).Tries(1_000).Check(serial =>
        {
            var day = Cells.ImportDate(serial);
            Assert.Equal(serial, Cells.ExportDate(day));
        });
    }
    // end snippet
}

public class DatesPageTests
{
    [Fact]
    public void The_failures_are_the_dates_pages() =>
        Failing.Capture(
            "dates",
            new Failing("a-year-on", "Desk.DateFailures.ACertificateIsValidForAYear"),
            new Failing("plus-months", "Desk.DateFailures.AMonthOnAndBackIsTheSameDay"),
            new Failing("there-and-back", "Desk.DateFailures.SteppingThereAndBackReturns"),
            new Failing("clock-backwards", "Desk.DateFailures.ARunNeverTakesLessThanNothing"),
            new Failing("an-hour-later", "Desk.DateFailures.AReminderComesAnHourAfterTheStart"),
            new Failing("serial-nanoseconds", "Desk.DateFailures.ACellsDateRoundTripsToTheTick"),
            new Failing("importing-cells", "Desk.DateFailures.AnImportedCellExportsAsItWas"));
}
