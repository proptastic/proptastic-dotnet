namespace Proptastic;

// Domains found from a type.
public static partial class Properties
{
    /// <summary>
    /// Values of <typeparamref name="T"/>, found from the type: scalars from their words, enums in
    /// order of value, positional records property by property, and each <c>required</c> member
    /// a record's constructor doesn't set as its type says, nullable types as optionals, and
    /// arrays, lists, sets and dictionaries from their element types. A record that holds itself
    /// through a list or a nullable property is drawn ever shallower, so every draw ends.
    /// <c>.With(trade =&gt; trade.Quantity, d)</c> gives a property a domain of its own.
    /// </summary>
    /// <typeparam name="T">What to draw.</typeparam>
    /// <returns>The domain.</returns>
    /// <example>
    /// <code>
    /// public record Trade(string Symbol, int Quantity);
    ///
    /// ForAll(Any&lt;Trade>()).Check(trade => Assert.Equal(trade, trade with { }));
    /// </code>
    /// </example>
    public static Any<T> Any<T>() => new();
}
