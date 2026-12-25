// Formats: base64 drawn by construction and as a strict decoder must refuse it, hostile paths,
// number-like text, and formats as recipes.
using System.Globalization;
using Proptastic.Docs.Support;
using Xunit;
using static Proptastic.Properties;

namespace Formats;

/// <summary>A checkout's one rule here: it never writes into <c>.git</c>, a name it compares exactly.</summary>
public static class Checkout
{
    // snippet: checkout-accepts
    public static bool Accepts(string path) => !path.Split('/').Contains(".git");
    // end snippet
}

/// <summary>A colour parser's one rule here: <c>#rgb</c> and <c>#rgba</c> are the short forms.</summary>
public static class Colours
{
    public static bool IsShort(string colour) => colour.Length is 4 or 5;
}

/// <summary>Quantities typed into an order form.</summary>
public static class Quantities
{
    // snippet: quantity-parse
    /// <summary>The quantity typed, or none if it isn't a whole number.</summary>
    public static int? Parse(string text)
    {
        var invariant = CultureInfo.InvariantCulture;
        return int.TryParse(text.Trim(), invariant, out var typed) ? typed : null;
    }
    // end snippet
}

public class FormatsTests
{
    // snippet: base64-round-trip
    [Fact]
    public void ABase64TextDecodesAndEncodesBack()
    {
        ForAll(Bytes().InBase64())
            .Check(text =>
            {
                var bytes = Convert.FromBase64String(text);
                Assert.Equal(text, Convert.ToBase64String(bytes));
            });
    }
    // end snippet

    // snippet: base64-non-canonical
    [Fact, FailsOnPurpose("formats")]
    public void OnlyOneTextDecodesToTheseBytes()
    {
        ForAll(Bytes().NonEmpty().InBase64().NonCanonical())
            .Check(text =>
            {
                byte[] bytes;
                try
                {
                    bytes = Convert.FromBase64String(text);
                }
                catch (FormatException)
                {
                    return; // refusing it is right
                }
                Assert.Equal(text, Convert.ToBase64String(bytes));
            });
    }
    // end snippet

    // snippet: paths-checkout
    [Fact, FailsOnPurpose("formats")]
    public void ACheckoutNeverWritesIntoDotGit()
    {
        ForAll(Paths())
            .Check(path =>
            {
                if (Checkout.Accepts(path))
                {
                    foreach (var name in path.Split('/'))
                    {
                        Assert.NotEqual(".git", name.ToLowerInvariant());
                    }
                }
            });
    }
    // end snippet

    // snippet: numerals-quantity
    [Fact, FailsOnPurpose("formats")]
    public void AQuantityReadsAsItWasTyped()
    {
        ForAll(Numerals())
            .Check(text =>
            {
                if (Quantities.Parse(text) is { } typed)
                {
                    var shown = typed.ToString(CultureInfo.InvariantCulture);
                    Assert.Equal(text, shown);
                }
            });
    }
    // end snippet

    // snippet: hex-colour
    const string Hex = "[0-9a-fA-F]";
    const string Colour = $"#({Hex}{{3,4}}|{Hex}{{6}}|{Hex}{{8}})";

    [Fact]
    public void AColourParsesToItsRgb()
    {
        ForAll(Strings().Matching(Colour).Edges("#000000", "#FFFFFF", "#fff"))
            .Check(colour =>
            {
                bool shortForm = colour.Length <= 5;
                Assert.Equal(shortForm, Colours.IsShort(colour));
            });
    }
    // end snippet

    // snippet: locales
    [Fact, FailsOnPurpose("formats")]
    public void ATitleLowersTheSameEverywhere()
    {
        var cultures = Elements(
            CultureInfo.InvariantCulture,
            CultureInfo.GetCultureInfo("tr"),
            CultureInfo.GetCultureInfo("az"),
            CultureInfo.GetCultureInfo("lt"));
        ForAll(cultures)
            .Check(culture =>
            {
                var lowered = "TITLE".ToLower(culture);
                Assert.Equal("title", lowered);
            });
    }
    // end snippet
}

public class FormatsPageTests
{
    private const string Test = "Formats.FormatsTests.";

    [Fact]
    public void The_failures_are_the_formats_pages() =>
        Failing.Capture(
            "formats",
            new Failing("base64-non-canonical", Test + "OnlyOneTextDecodesToTheseBytes"),
            new Failing("paths-checkout", Test + "ACheckoutNeverWritesIntoDotGit"),
            new Failing("numerals-quantity", Test + "AQuantityReadsAsItWasTyped"));
}
