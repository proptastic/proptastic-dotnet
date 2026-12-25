namespace Proptastic;

// The floating-point domains: doubles and floats.
public static partial class Properties
{
    /// <summary>
    /// Every <c>double</c>, NaN and the infinities among them; <c>Finite()</c> leaves those out,
    /// and so does any bound. A failure shrinks to the plainest number that still fails, <c>0.0</c>
    /// if it can.
    /// </summary>
    /// <returns>The doubles.</returns>
    /// <example>
    /// <code>
    /// var invariant = CultureInfo.InvariantCulture;
    /// ForAll(Doubles())
    ///     .Check(x => Assert.Equal(x, double.Parse(x.ToString("R", invariant), invariant)));
    /// </code>
    /// </example>
    public static Doubles<double> Doubles() => new("Doubles()");

    /// <summary>Every <c>float</c>, by the laws <c>Doubles()</c> draws by, in a float's own range.</summary>
    /// <returns>The floats.</returns>
    /// <example>
    /// <code>
    /// ForAll(Floats())
    ///     .Check(x => Assert.Equal(x, (float)(double)x));
    /// </code>
    /// </example>
    public static Doubles<float> Floats() => new("Floats()");
}
