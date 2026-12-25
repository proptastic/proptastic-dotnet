using System;

namespace Proptastic.Report.Spellings;

/// <summary>A <see cref="DateOnly"/> as ISO 8601 writes it, <c>2000-02-29</c>, and pinned as <c>new DateOnly(2000, 2, 29)</c>.</summary>
internal sealed class DateSpelling : Spelling<DateOnly>
{
    protected override Spelled Of(DateOnly value) => new Text(Dates.DayOf(value).ToString());

    protected override Spelled Written(DateOnly value) =>
        new Text(FormattableString.Invariant($"new DateOnly({value.Year}, {value.Month}, {value.Day})"));
}
