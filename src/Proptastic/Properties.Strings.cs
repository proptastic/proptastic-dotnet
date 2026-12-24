namespace Proptastic;

// The string domains.
public static partial class Properties
{
    /// <summary>Strings of any Unicode scalars, shortest first, leaning to the characters where bugs live.</summary>
    /// <returns>The strings.</returns>
    public static Strings Strings() => new(new Strings.Spec(new Sizing { Words = SizeWords.Lengths }), null);
}
