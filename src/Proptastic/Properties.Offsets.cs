using System;

namespace Proptastic;

// Fixed offsets from UTC.
public static partial class Properties
{
    /// <summary>
    /// Fixed offsets from UTC, as <see cref="TimeSpan"/>s, in whole minutes from -18:00 to +18:00,
    /// as every edition draws them, edges at half and quarter hours and the extremes. A failure
    /// shrinks toward UTC. A <see cref="DateTimeOffset"/> holds only -14:00 to +14:00, so
    /// <c>new DateTimeOffset(dateTime, offset)</c> throws past them: a test that builds one
    /// decides what an offset past them means, as a parser of another system's offsets must.
    /// </summary>
    /// <returns>The offsets.</returns>
    /// <example>
    /// <code>
    /// ForAll(Offsets()).Check(offset =>
    ///     Assert.InRange(offset, TimeSpan.FromHours(-18), TimeSpan.FromHours(18)));
    /// </code>
    /// </example>
    public static Domain<TimeSpan> Offsets() => new Offsets();
}
