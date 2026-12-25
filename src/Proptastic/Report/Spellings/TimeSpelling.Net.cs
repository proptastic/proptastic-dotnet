using System;
using System.Globalization;

namespace Proptastic.Report.Spellings;

/// <summary>
/// A <see cref="TimeOnly"/> as ISO 8601 writes it, <c>09:30:15.500</c>, and pinned as the
/// constructor that makes it: <c>new TimeOnly(9, 30, 15, 500)</c>, with microseconds where it has
/// them, or its ticks where it has a part of a microsecond.
/// </summary>
internal sealed class TimeSpelling : Spelling<TimeOnly>
{
    protected override Spelled Of(TimeOnly value) => new Text(Time.Of(value).ToString());

    protected override Spelled Written(TimeOnly value) => new Text(value switch
    {
        _ when value.Ticks % 10 != 0 => string.Create(CultureInfo.InvariantCulture, $"new TimeOnly({value.Ticks})"),
        { Microsecond: not 0 } => string.Create(
            CultureInfo.InvariantCulture,
            $"new TimeOnly({value.Hour}, {value.Minute}, {value.Second}, {value.Millisecond}, {value.Microsecond})"),
        { Millisecond: not 0 } => string.Create(CultureInfo.InvariantCulture, $"new TimeOnly({value.Hour}, {value.Minute}, {value.Second}, {value.Millisecond})"),
        { Second: not 0 } => string.Create(CultureInfo.InvariantCulture, $"new TimeOnly({value.Hour}, {value.Minute}, {value.Second})"),
        _ => string.Create(CultureInfo.InvariantCulture, $"new TimeOnly({value.Hour}, {value.Minute})"),
    });
}
