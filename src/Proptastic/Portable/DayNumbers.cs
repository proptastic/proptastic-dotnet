using System;

namespace Proptastic;

/// <summary>
/// The members of .NET's <c>DateOnly</c> and <c>TimeOnly</c> the library reads, on the
/// <c>DateTime</c> and <c>TimeSpan</c> .NET Standard 2.1's <c>Dates()</c> and <c>Times()</c>
/// draw in their place: a date is its day's midnight, and a time of day its span from midnight.
/// </summary>
internal static class DayNumbers
{
    extension(DateTime)
    {
        /// <summary>The midnight <paramref name="dayNumber"/> days after 1 January 0001.</summary>
        public static DateTime FromDayNumber(int dayNumber) => new(dayNumber * TimeSpan.TicksPerDay, DateTimeKind.Unspecified);
    }

    extension(DateTime date)
    {
        /// <summary>The days from 1 January 0001 to the date, its time of day left out.</summary>
        public int DayNumber => (int)(date.Ticks / TimeSpan.TicksPerDay);
    }
}
