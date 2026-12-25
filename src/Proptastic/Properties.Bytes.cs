namespace Proptastic;

// Byte strings.
public static partial class Properties
{
    /// <summary>
    /// Byte strings, <c>byte[]</c>s, shortest first, each byte from 0x00 to 0xFF; one try in 8 an
    /// edge: empty, all zero, all 0xFF, or invalid UTF-8 a decoder must refuse. A counterexample
    /// shrinks toward the empty array and prints in hex, <c>[0xCA, 0xFE]</c>.
    /// </summary>
    /// <returns>The byte strings.</returns>
    /// <example>
    /// <code>
    /// ForAll(Bytes()).Check(data =>
    ///     Assert.Equal(data, Convert.FromBase64String(Convert.ToBase64String(data))));
    /// </code>
    /// </example>
    public static Bytes Bytes() => new(new Sizing());
}
