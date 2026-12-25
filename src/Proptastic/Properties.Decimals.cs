namespace Proptastic;

// Exact decimals.
public static partial class Properties
{
    /// <summary>
    /// Exact <c>decimal</c>s with at most 10 places, <c>Places(n)</c> for more or fewer; bound
    /// them with <c>AtLeast</c>, <c>AtMost</c>, <c>GreaterThan</c> and <c>LessThan</c>. A failure
    /// shrinks to fewer places, then toward 0; one try in five is an edge, such as a tie.
    /// </summary>
    /// <returns>The decimals.</returns>
    /// <example>
    /// <code>
    /// var invariant = CultureInfo.InvariantCulture;
    /// ForAll(Decimals()).Check(amount =>
    ///     Assert.Equal(amount, decimal.Parse(amount.ToString(invariant), invariant)));
    /// </code>
    /// </example>
    public static Decimals Decimals() => new("Decimals()", null, null, 10);
}
