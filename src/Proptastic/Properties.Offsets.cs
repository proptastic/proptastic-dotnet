using System;

namespace Proptastic;

// Fixed offsets from UTC.
public static partial class Properties
{
    /// <summary>
    /// Fixed offsets from UTC, as <see cref="TimeSpan"/>s, in whole minutes from -14:00 to +14:00,
    /// the ones a <see cref="DateTimeOffset"/> takes, edges at half and quarter hours and the
    /// extremes. A failure shrinks toward UTC.
    /// </summary>
    /// <returns>The offsets.</returns>
    public static Domain<TimeSpan> Offsets() => new Offsets();
}
