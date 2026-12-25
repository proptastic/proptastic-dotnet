// Types only some languages have: an unsigned counter kept in a long and compared as signed,
// bytes drawn by type, and a result as an abstract record of two.
using Proptastic;
using Proptastic.Docs.Support;
using Xunit;
using static Proptastic.Properties;

namespace Types;

/// <summary>Code that keeps unsigned 64-bit counters in a <c>long</c>, as a wire format or a database column sends them.</summary>
public static class Counters
{
    // snippet: signed-compare
    /// <summary>
    /// Whether counter <paramref name="a"/> is past <paramref name="b"/>,
    /// both unsigned.
    /// </summary>
    public static bool IsPast(long a, long b) => a > b;
    // end snippet
}

// snippet: result
/// <summary>What parsing gave: a value, or why there's none.</summary>
public abstract record Parsed
{
    public sealed record Ok(int Value) : Parsed;

    public sealed record Err(string Message) : Parsed;
}
// end snippet

public class LanguageTypesTests
{
    // snippet: unsigned-64
    /// <summary>Every unsigned 64-bit value, drawn as itself.</summary>
    static Domain<ulong> Unsigned64() => Integers<ulong>();
    // end snippet

    // snippet: unsigned-past
    [Fact, FailsOnPurpose("language-types")]
    public void ALargerCounterIsPast()
    {
        ForAll(Unsigned64(), Unsigned64())
            .Check((later, earlier) =>
            {
                long laterBits = unchecked((long)later);
                long earlierBits = unchecked((long)earlier);
                bool past = Counters.IsPast(laterBits, earlierBits);
                Assert.Equal(later > earlier, past);
            });
    }
    // end snippet

    // snippet: byte-recipe
    static Domain<sbyte> Flags() => Integers<sbyte>();

    static Domain<byte> Octets() => Integers<byte>();
    // end snippet

    // snippet: result-domain
    static Domain<Parsed> Results() =>
        OneOf<Parsed>(
            Integers().Map(value => (Parsed)new Parsed.Ok(value)),
            Strings().Map(message => (Parsed)new Parsed.Err(message)));
    // end snippet

    [Fact]
    public void AResultIsOkFirst() =>
        ForAll(Results(), Flags(), Octets()).Check((result, flag, octet) => Assert.Equal(result, result));
}

public class LanguageTypesPageTests
{
    [Fact]
    public void The_failure_is_the_language_types_pages() =>
        Failing.Capture("language-types", new Failing("unsigned-past", "Types.LanguageTypesTests.ALargerCounterIsPast"));
}
