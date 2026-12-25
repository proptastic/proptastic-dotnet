namespace Proptastic;

// Integers of any size.
public static partial class Properties
{
    /// <summary>
    /// Integers of any size, <c>BigInteger</c>s: unbounded, <c>Int128</c>'s range, drawn as
    /// <c>Integers&lt;Int128&gt;()</c> draws it; bound it past that with <c>AtLeast</c>,
    /// <c>AtMost</c>, <c>GreaterThan</c> and <c>LessThan</c>. A failure shrinks toward 0, or the
    /// bound nearest it.
    /// </summary>
    /// <returns>The big integers.</returns>
    public static BigIntegers BigIntegers() => new("BigIntegers()", null, null);
}
