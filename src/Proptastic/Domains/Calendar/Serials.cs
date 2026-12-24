using System;
using System.Collections.Generic;
using System.Linq;

namespace Proptastic;

/// <summary>A system of spreadsheet serial dates: a date and time as a number of days (decision 85).</summary>
public enum Serial
{
    /// <summary>
    /// Excel's default: serial 1 is 1 January 1900, and serial 60 is 29 February 1900, a day that
    /// never was, kept from Lotus 1-2-3; from 1 March 1900, serial 61, a serial is the days since
    /// 30 December 1899. Nothing before 1900.
    /// </summary>
    Excel1900,

    /// <summary>Excel's other system, once the Mac's default: serial 0 is 1 January 1904, 1,462 below 1900's.</summary>
    Excel1904,

    /// <summary>
    /// OLE Automation's, as <see cref="DateTime.ToOADate"/> writes it: the days since midnight, 30
    /// December 1899, from 1 January 100; a negative value's fraction counts forward from its day,
    /// so -1.25 is 06:00 on 29 December 1899.
    /// </summary>
    OleAutomation,
}

/// <summary>Serial numbers and the dates and times they stand for, in each <see cref="Serial"/> system.</summary>
internal static class Serials
{
    /// <summary>Day 0 of OLE Automation, and of Excel 1900 from 1 March 1900 on.</summary>
    private static readonly Day OleZero = Day.Of(1899, 12, 30);

    /// <summary>Day 0 of Excel 1904.</summary>
    private static readonly Day Excel1904Zero = Day.Of(1904, 1, 1);

    /// <summary>1 March 1900, serial 61 in Excel 1900: the day after the 29 February that never was.</summary>
    private static readonly Day March1900 = Day.Of(1900, 3, 1);

    /// <summary>The last date every system holds: 31 December 9999.</summary>
    private static readonly Day Last = Day.Of(9_999, 12, 31);

    /// <summary>The first date <paramref name="system"/> holds.</summary>
    internal static Day First(Serial system) => system switch
    {
        Serial.Excel1900 => Day.Of(1900, 1, 1),
        Serial.Excel1904 => Excel1904Zero,
        _ => Day.Of(100, 1, 1),
    };

    /// <summary><paramref name="at"/>'s serial: its date's, and its time as a fraction of a day after it, so a negative value's fraction counts forward.</summary>
    internal static double SerialOf(Stamp at, Serial system)
    {
        double day = system switch
        {
            Serial.Excel1900 => at.Day.Number - OleZero.Number - (at.Day < March1900 ? 1 : 0),
            Serial.Excel1904 => at.Day.Number - Excel1904Zero.Number,
            _ => at.Day.Number - OleZero.Number,
        };
        var fraction = (double)at.Time.Nanos / Time.Day;
        return day < 0 ? day - fraction : day + fraction;
    }

    /// <summary>
    /// The date and time whose serial in <paramref name="system"/> is <paramref name="serial"/>:
    /// none where none is, as for Excel 1900's 0 and 60, and none before the system's first day.
    /// </summary>
    internal static Stamp? At(double serial, Serial system)
    {
        if (!(Math.Abs(serial) <= 1e7))
        {
            return null;
        }
        var whole = Math.Truncate(serial);
        var date = (system == Serial.Excel1904 ? Excel1904Zero : OleZero).Plus((long)whole);
        if (system == Serial.Excel1900 && date < March1900)
        {
            date = date.Plus(1);
        }
        if (date < First(system))
        {
            return null;
        }
        var at = new Stamp(date, new Time((ulong)Math.Round(Math.Abs(serial - whole) * Time.Day, MidpointRounding.AwayFromZero)));
        return SerialOf(at, system) == serial ? at : null;
    }

    /// <summary>
    /// The serials <paramref name="system"/> has that a range of dates reaches but no real date in
    /// it gives, or that sit where systems meet, the first the one a failure shrinks to.
    /// </summary>
    internal static List<double> Edges(Serial system, (Day Low, Day High) range, bool times)
    {
        bool Within(Day date) => date >= range.Low && date <= range.High;
        var before = OleZero.Plus(-1);
        return system switch
        {
            Serial.Excel1900 =>
            [
                .. range.Low <= Day.Of(1900, 2, 28) && range.High >= March1900 ? [60.0] : Array.Empty<double>(),
                .. range.Low <= Day.Of(1900, 1, 1) ? [0.0] : Array.Empty<double>(),
                .. new (double Serial, Day Date)[] { (59, Day.Of(1900, 2, 28)), (61, March1900), (1_462, Excel1904Zero) }
                    .Where(each => Within(each.Date)).Select(each => each.Serial),
            ],
            Serial.Excel1904 => Within(Excel1904Zero) ? [0.0] : [],
            _ =>
            [
                .. times && Within(before) ? [-1.25] : Array.Empty<double>(),
                .. Within(before) ? [-1.0] : Array.Empty<double>(),
                .. Within(OleZero) ? [0.0] : Array.Empty<double>(),
            ],
        };
    }

    /// <summary>
    /// The range a domain from <paramref name="range"/> takes in <paramref name="system"/>, as
    /// <paramref name="said"/>: refused where a bound said is outside what the system holds; a
    /// lower end left unsaid moves up to its first.
    /// </summary>
    internal static (Day Low, Day High) Range(string said, (Day Low, Day High) range, bool lowSaid, Serial system)
    {
        var first = First(system);
        if (range.High > Last || (lowSaid && range.Low < first))
        {
            throw new ArgumentException(
                $"proptastic: {said}.InSerials(Serial.{system}) draws dates from {first} to {Last}, which {system} holds; bound them within it");
        }
        return (range.Low > first ? range.Low : first, range.High);
    }
}

/// <summary>
/// Dates, or dates and times, as serial numbers in one <see cref="Serial"/> system: made by
/// <c>InSerials</c> on <c>Dates()</c> or <c>DateTimes()</c>. Each drawn value, edges and all,
/// converted, so a counterexample shrinks with the date. One more class of edges joins the
/// calendar's, drawn about as often as one of them: the serials no real date gives, and, for
/// date-times, the times whose fraction of a day is 0, 0.5, a millisecond, or under half a
/// millisecond before 1.
/// </summary>
internal sealed class InSerials : Domain<double>
{
    /// <summary>How often a serial edge is drawn: about as often as one calendar class is.</summary>
    private const double Share = 0.2 / 8;

    /// <summary>Times of day whose fractions are edges: 0, 0.5, a millisecond, and under half a millisecond before 1.</summary>
    private static readonly Time[] Times = [new(0), new(Time.Day / 2), new(1_000_000), new(Time.Day - 400_000)];

    private readonly Domain<Stamp> values;
    private readonly Serial system;
    private readonly List<double> serials;
    private readonly bool times;
    private readonly string said;

    internal InSerials(string said, Domain<Stamp> values, Serial system, (Day Low, Day High) range, bool times)
    {
        this.said = $"{said}.InSerials(Serial.{system})";
        this.values = values;
        this.system = system;
        this.times = times;
        serials = Serials.Edges(system, range, times);
    }

    internal override string Shape => said;

    private int EdgeCount => serials.Count + (times ? Times.Length : 0);

    /// <summary>
    /// The value first, then whether to put an edge in its place: so an edge's choices are the
    /// value's and more, and a counterexample shrinks to the anchor's serial.
    /// </summary>
    public override double Draw(Source source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var mark = source.Mark;
        var value = Floored(source.Draw(values));
        if (EdgeCount == 0 || !source.Edge(Share))
        {
            return Serials.SerialOf(value, system);
        }
        var pick = (int)source.Even((ulong)EdgeCount - 1);
        var edge = pick < serials.Count ? serials[pick] : Serials.SerialOf(value with { Time = Times[pick - serials.Count] }, system);
        source.Plainly(mark, source.Checked(this, edge, PlainChoices(edge)));
        return edge;
    }

    /// <summary>The date and time's choices, where a real one has the serial, then no edge.</summary>
    internal override IReadOnlyList<ulong>? PlainChoices(double value) =>
        Serials.At(value, system) is { } at && values.PlainChoices(at) is { } plain ? (EdgeCount > 0 ? [.. plain, 0] : plain) : null;

    /// <summary><paramref name="at"/> at its tick, as a .NET date-time holds it (N2).</summary>
    private static Stamp Floored(Stamp at) => at with { Time = at.Time.Floored };
}

/// <summary>Dates as stamps at midnight, for a serial domain.</summary>
internal sealed class Midnights(Days days) : Domain<Stamp>
{
    internal override string Shape => "Midnights";

    public override Stamp Draw(Source source) => new(days.Draw(source), new Time(0));

    internal override IReadOnlyList<ulong>? PlainChoices(Stamp value) => value.Time.Nanos == 0 ? days.PlainChoices(value.Day) : null;
}
