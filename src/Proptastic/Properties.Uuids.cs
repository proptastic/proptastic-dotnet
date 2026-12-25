using System;

namespace Proptastic;

// UUIDs.
public static partial class Properties
{
    /// <summary>
    /// UUIDs of version 4 and 7, <c>Guid</c>s, their version and variant set so none is invalid;
    /// about one try in five the nil UUID or the max. A failure shrinks to
    /// <c>00000000-0000-4000-8000-000000000000</c>.
    /// </summary>
    /// <returns>The UUIDs.</returns>
    /// <example>
    /// <code>
    /// ForAll(Uuids())
    ///     .Check(id => Assert.Equal(id, Guid.Parse(id.ToString())));
    /// </code>
    /// </example>
    public static Domain<Guid> Uuids() => new Uuids();
}
