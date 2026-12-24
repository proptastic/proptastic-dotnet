namespace Proptastic.Random;

/// <summary>How a run's seed and a test's name become the seed of the test's random stream.</summary>
internal static class Streams
{
    /// <summary>
    /// Set apart from the seed itself, so a stream's first draws aren't the seed's own: Rust's,
    /// Java's and Swift's constant.
    /// </summary>
    internal const ulong StreamKey = 0x012E_7177;

    /// <summary>
    /// The seed of a property's random stream: the run's seed and the test's name mixed, so seeds
    /// a few apart draw unrelated streams, and two tests of one name draw the same (decision 12).
    /// The name is the test method's, never its class's, so mutastic's renamed copies of a test
    /// draw what the original drew. Rust's and Swift's formula.
    /// </summary>
    internal static ulong StreamSeed(Seed seed, string name) =>
        Mixed(unchecked(Mixed(seed.Value ^ StreamKey) + Fnv1a(name)));

    /// <summary>
    /// The value's bits spread over all 64, so inputs a few apart give outputs nothing alike:
    /// Stafford's mix 13, the finaliser Java's <c>SplittableRandom</c> draws each value through.
    /// </summary>
    internal static ulong Mixed(ulong value)
    {
        unchecked
        {
            var bits = (value ^ (value >> 30)) * 0xBF58_476D_1CE4_E5B9;
            bits = (bits ^ (bits >> 27)) * 0x94D0_49BB_1331_11EB;
            return bits ^ (bits >> 31);
        }
    }

    /// <summary>
    /// FNV-1a, 64 bits, over the text's UTF-8: a name's hash that's the same on every platform
    /// and runtime, as <c>string.GetHashCode</c> is not.
    /// </summary>
    internal static ulong Fnv1a(string text)
    {
        var hash = 0xCBF2_9CE4_8422_2325UL;
        foreach (var octet in System.Text.Encoding.UTF8.GetBytes(text))
        {
            hash = unchecked((hash ^ octet) * 0x0100_0000_01B3);
        }
        return hash;
    }
}
