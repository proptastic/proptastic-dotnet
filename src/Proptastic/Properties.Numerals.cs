namespace Proptastic;

// Text that looks like a number.
public static partial class Properties
{
    /// <summary>
    /// Text that looks like a number, for code that parses one: a whole number, perhaps with a
    /// point and up to three digits, and one try in 8 an edge where parsers disagree, such as
    /// <c>"-"</c>, <c>"1e5"</c>, <c>"0x1F"</c>, <c>" 1 "</c> or Arabic-Indic digits. A failure
    /// shrinks toward <c>"0"</c>, or among the edges toward <c>"-"</c>.
    /// </summary>
    /// <returns>The numerals.</returns>
    /// <example>
    /// <code>
    /// var invariant = CultureInfo.InvariantCulture;
    /// ForAll(Numerals()).Check(text =>
    ///     Assert.Null(Xunit.Record.Exception(() => decimal.TryParse(text, invariant, out _))));
    /// </code>
    /// </example>
    public static Domain<string> Numerals() => new Numerals();
}
