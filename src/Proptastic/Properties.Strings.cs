namespace Proptastic;

// The string domains.
public static partial class Properties
{
    /// <summary>Strings of any Unicode scalars, shortest first, leaning to the characters where bugs live.</summary>
    /// <returns>The strings.</returns>
    /// <example>
    /// <code>
    /// ForAll(Strings())
    ///     .Check(text => Assert.Equal(text, string.Concat(text.EnumerateRunes())));
    /// </code>
    /// </example>
    public static Strings Strings() => new(new Strings.Spec(new Sizing { Words = SizeWords.Lengths }), null);
}
