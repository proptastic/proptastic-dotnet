using System;
using System.Globalization;

namespace Proptastic.Report.Spellings;

/// <summary>
/// A <see cref="TimeSpan"/> as Java's <c>Duration</c> writes it, <c>PT2H1S</c>, and pinned as the
/// shortest factory that makes it: <c>TimeSpan.Zero</c>, <c>TimeSpan.FromSeconds(7201)</c>,
/// <c>TimeSpan.FromMilliseconds(250)</c>, or <c>TimeSpan.FromTicks(…)</c>.
/// </summary>
internal sealed class DurationSpelling : Spelling<TimeSpan>
{
    protected override Spelled Of(TimeSpan value) => new Text(Lapse.Of(value).ToString());

    protected override Spelled Written(TimeSpan value) => new Text(value.Ticks switch
    {
        0 => "TimeSpan.Zero",
        var ticks when ticks % TimeSpan.TicksPerSecond == 0 => Factory("FromSeconds", ticks / TimeSpan.TicksPerSecond),
        var ticks when ticks % TimeSpan.TicksPerMillisecond == 0 => Factory("FromMilliseconds", ticks / TimeSpan.TicksPerMillisecond),
        var ticks => Factory("FromTicks", ticks),
    });

    private static string Factory(string name, long count) => string.Create(CultureInfo.InvariantCulture, $"TimeSpan.{name}({count})");
}
