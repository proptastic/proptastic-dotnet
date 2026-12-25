using System;
using System.Globalization;
using System.Linq;
using Proptastic.Choices;
using Xunit;
using static Proptastic.Properties;
using static Proptastic.Tests.Contract.Contract;

namespace Proptastic.Tests.Domains.Calendar;

/// <summary><c>InSerials</c>, ported from Rust's tests, held to the contract's golden serials and to what Java's edition draws.</summary>
public class SerialsTests
{
    private const string Max = "18446744073709551615";

    private static Stamp Parsed(string text)
    {
        var at = DateTime.Parse(text, CultureInfo.InvariantCulture);
        return Stamp.Of(at.Ticks);
    }

    private static (double Serial, string Choices) Replayed(Domain<double> domain, string choices)
    {
        var source = Source.Replay([.. choices.Replace("max", Max, StringComparison.Ordinal).Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(choice => new Choice(ulong.Parse(choice, CultureInfo.InvariantCulture), ulong.MaxValue))]);
        var serial = source.Draw(domain);
        return (serial, source.Choices.Text);
    }

    private static void Draws(Domain<double> domain, params (string Choices, double Wanted)[] goldens)
    {
        foreach (var (choices, wanted) in goldens)
        {
            Assert.Equal(wanted, Replayed(domain, choices).Serial);
        }
    }

    [Fact]
    public void Each_serial_is_the_contracts()
    {
        (string Name, Serial System)[] systems = [("EXCEL_1900", Serial.Excel1900), ("EXCEL_1904", Serial.Excel1904), ("OLE_AUTOMATION", Serial.OleAutomation)];
        var golden = Section("calendar", "serials", "golden").AsObject();
        Assert.Equal(systems.Length, golden.Count);
        foreach (var (name, system) in systems)
        {
            foreach (var pair in golden[name]!.AsArray())
            {
                var when = Parsed((string)pair!["at"]!);
                var serial = (double)pair["serial"]!;
                Assert.Equal(serial, Serials.SerialOf(when, system));
                Assert.Equal(when, Serials.At(serial, system));
            }
        }
    }

    [Fact]
    public void A_serial_no_date_gives_has_none()
    {
        Assert.Null(Serials.At(0, Serial.Excel1900));
        Assert.Null(Serials.At(0.5, Serial.Excel1900));
        Assert.Equal(Parsed("1900-01-01T00:00"), Serials.At(1, Serial.Excel1900));
        Assert.Null(Serials.At(60, Serial.Excel1900));
        Assert.Equal(Parsed("1900-03-01T00:00"), Serials.At(61, Serial.Excel1900));
        Assert.Equal(Parsed("1900-02-28T00:00"), Serials.At(59, Serial.Excel1900));
        Assert.Equal(Parsed("1904-01-01T00:00"), Serials.At(0, Serial.Excel1904));
        Assert.Null(Serials.At(-1, Serial.Excel1904));
        Assert.Equal(Parsed("0100-01-01T00:00"), Serials.At(-657_434, Serial.OleAutomation));
        Assert.Null(Serials.At(-657_435, Serial.OleAutomation));
        Assert.Null(Serials.At(double.NaN, Serial.OleAutomation));
        Assert.Equal(Day.Of(1899, 12, 30).Plus(10_000_000), Serials.At(1e7, Serial.OleAutomation)?.Day);
        Assert.Equal(0.25, Serials.SerialOf(Parsed("1899-12-30T06:00"), Serial.OleAutomation));
        Assert.Null(Serials.At(double.PositiveInfinity, Serial.OleAutomation));
        Assert.Null(Serials.At(1e8, Serial.OleAutomation));
        Assert.Null(Serials.At(-1e8, Serial.OleAutomation));
        Assert.Null(Serials.At(2.9999999999999996, Serial.OleAutomation));
        Assert.Equal(new DateTime(2011, 7, 5, 6, 0, 0).ToOADate(), Serials.SerialOf(Parsed("2011-07-05T06:00"), Serial.OleAutomation));
    }

    [Fact]
    public void The_edges_are_the_ones_the_range_reaches()
    {
        var wide = (Day.Of(1899, 12, 1), Day.Of(1905, 1, 1));
        Assert.Equal([60.0, 0, 59, 61, 1_462], Serials.Edges(Serial.Excel1900, wide, false));
        Assert.Equal([0.0], Serials.Edges(Serial.Excel1904, wide, false));
        Assert.Equal([-1.25, -1, 0], Serials.Edges(Serial.OleAutomation, wide, true));
        Assert.Equal([-1.0, 0], Serials.Edges(Serial.OleAutomation, wide, false));
        Assert.Equal([61.0], Serials.Edges(Serial.Excel1900, (Day.Of(1900, 3, 1), Day.Of(1900, 3, 31)), false));
        Assert.Equal([60.0, 59, 61], Serials.Edges(Serial.Excel1900, (Day.Of(1900, 2, 28), Day.Of(1900, 3, 1)), false));
        Assert.Equal([59.0], Serials.Edges(Serial.Excel1900, (Day.Of(1900, 2, 28), Day.Of(1900, 2, 28)), false));
        var later = (Day.Of(1904, 1, 2), Day.Of(2000, 1, 1));
        Assert.Empty(Serials.Edges(Serial.Excel1900, later, true));
        Assert.Empty(Serials.Edges(Serial.Excel1904, later, true));
        var zero = Day.Of(1899, 12, 30);
        Assert.Equal([0.0], Serials.Edges(Serial.OleAutomation, (zero, zero), true));
        Assert.Equal([-1.25, -1], Serials.Edges(Serial.OleAutomation, (zero.Plus(-1), zero.Plus(-1)), true));
    }

    [Fact]
    public void A_range_past_what_the_system_holds_is_refused_and_an_unsaid_low_end_moves_up()
    {
        var window = (Day.Of(1900, 1, 1), Day.Of(2100, 12, 31));
        Assert.Equal(Day.Of(1904, 1, 1), Serials.Range("d", window, false, Serial.Excel1904).Low);
        Assert.Equal(window, Serials.Range("d", window, true, Serial.Excel1900));
        var early = (Day.Of(99, 12, 31), Day.Of(2000, 1, 1));
        Assert.Equal(Day.Of(100, 1, 1), Serials.Range("d", early, false, Serial.OleAutomation).Low);
        Assert.Equal(
            "proptastic: d.InSerials(Serial.OleAutomation) draws dates from 0100-01-01 to 9999-12-31, which OleAutomation holds; bound them within it",
            Assert.Throws<ArgumentException>(() => Serials.Range("d", early, true, Serial.OleAutomation)).Message);
        Assert.Throws<ArgumentException>(() => Serials.Range("d", (Day.Of(2000, 1, 1), Day.Of(10_000, 1, 1)), false, Serial.Excel1900));
    }

    [Fact]
    public void A_dates_serial_draws_from_its_choices_as_javas_edition_does()
    {
        Draws(Dates().InSerials(Serial.Excel1900), ("", 36_892), ("0 1", 36_893), ("0 2 0", 36_891), ("0 0 1 0", 60), ("0 0 1 1", 0),
            ("0 0 1 2", 59), ("0 0 1 3", 61), ("0 0 1 4", 1_462), ("1 0 1 1", 60), ("0 max", 1));
        Draws(Dates().InSerials(Serial.Excel1904), ("", 35_430), ("0 1", 35_431), ("0 0 1 0", 0), ("0 max", 71_953));
        Draws(Dates().InSerials(Serial.OleAutomation), ("", 36_892), ("0 0 1 0", 36_892), ("0 max", 2));
        Draws(Dates().AtLeast(new(2000, 1, 1)).InSerials(Serial.Excel1900), ("", 36_892), ("0 1", 36_893));
        Draws(Dates().Excluding(DayOfWeek.Saturday).InSerials(Serial.Excel1900), ("", 36_892), ("0 2 0", 36_891), ("0 0 1 0", 60));
        Draws(Dates().AtLeast(new(1899, 12, 1)).AtMost(new(1900, 2, 1)).InSerials(Serial.OleAutomation),
            ("", 33), ("0 0 1 0", -1), ("0 0 1 1", 0), ("0 3 0", 30));
    }

    [Fact]
    public void A_date_times_serial_draws_from_its_choices_as_javas_edition_does()
    {
        Draws(DateTimes().InSerials(Serial.OleAutomation), ("", 36_892), ("0 0 43200 0", 36_892.5), ("0 max 0 0", 2));
        Draws(DateTimes().AtLeast(new(1899, 12, 29)).AtMost(new(1900, 1, 2)).InSerials(Serial.OleAutomation),
            ("", 3), ("0 1 0 0 1 0", -1.25), ("0 1 0 0 1 1", -1), ("0 1 0 0 1 2", 0), ("0 1 0 0 1 3", 2), ("0 1 0 0 1 4", 2.5),
            ("0 1 0 0 1 5", 2.000000011574074), ("0 1 0 0 1 6", 2.9999999953703704), ("0 1 21600 0 0", 2.25), ("0 4 21600 0 0", -1.25),
            ("0 4 0 0 0", -1));
        Draws(DateTimes().AtMost(new(1900, 3, 5)).InSerials(Serial.Excel1900),
            ("", 65), ("0 1 0 0 1 0", 60), ("0 1 0 0 1 4", 64), ("0 1 0 0 1 6", 64.00000001157407), ("0 1 0 0 1 7", 64.99999999537037),
            ("0 1 43200 0 0", 64.5));
        Draws(DateTimes().AtLeast(new(1950, 6, 1, 6, 0, 0)).InSerials(Serial.Excel1904), ("", 35_430));
    }

    [Fact]
    public void A_serials_plain_choices_are_its_dates_then_no_edge()
    {
        var excel = Dates().InSerials(Serial.Excel1900);
        Assert.Equal([0UL, 1, 0], excel.PlainChoices(36_893));
        Assert.Null(excel.PlainChoices(60));
        Assert.Null(excel.PlainChoices(0));
        Assert.Null(excel.PlainChoices(36_893.5));
        Assert.Equal([0UL, 1], Dates().InSerials(Serial.OleAutomation).PlainChoices(36_893));
        Assert.Equal([0UL, 0, 43_200, 0, 0], DateTimes().InSerials(Serial.OleAutomation).PlainChoices(36_892.5));
    }

    [Fact]
    public void An_edge_says_its_pick_and_its_plain_choices()
    {
        var excel = Dates().AtLeast(new(1900, 1, 1)).AtMost(new(1904, 1, 1)).InSerials(Serial.Excel1900);
        var source = Source.Replay([new(0, 1), new(0, 1), new(1, 1), new(2, 4)]);
        Assert.Equal(59, source.Draw(excel));
        Assert.Equal("0/0 1402/1460 0/0", new ChoiceSequence(source.Typed.Plain!).Text);
        Assert.Equal("0/0 0/1460 1/1 2/4", Replayed(excel, "0 0 1 2").Choices);
    }

    [Fact]
    public void A_low_bounds_time_is_kept_where_the_system_holds_its_day_and_one_before_it_is_refused()
    {
        Draws(DateTimes().AtLeast(new(1950, 6, 1, 6, 0, 0)).AtMost(new(1950, 6, 3)).InSerials(Serial.Excel1904), ("0 max 0 0 0", 16_953.25));
        Draws(DateTimes().InSerials(Serial.Excel1904), ("0 70860 0 0 0", 0), ("0 70862 0 0 0", 70_862));
        Assert.Equal(
            "proptastic: Dates().AtLeast(1899-01-01).InSerials(Serial.Excel1900) draws dates from 1900-01-01 to 9999-12-31, which Excel1900 holds; bound them within it",
            Assert.Throws<ArgumentException>(() => Dates().AtLeast(new(1899, 1, 1)).InSerials(Serial.Excel1900)).Message);
        Assert.Throws<ArgumentException>(() => DateTimes().AtLeast(new(1899, 1, 1)).InSerials(Serial.Excel1904));
    }
}
