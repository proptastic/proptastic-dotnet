// The fuzzing page's properties: any bytes read as a header or as none, which a plain run seldom
// fails, and headers built whole, which a plain run fails at once.
using Proptastic;
using Proptastic.Docs.Support;
using Xunit;
using static Proptastic.Properties;

namespace Fuzzing;

public class FuzzingTests
{
    // snippet: fuzzing-property
    [Fact]
    public void AnyBytesReadAsAHeaderOrNone() =>
        ForAll(Bytes().OfSize(atLeast: 6, atMost: 12))
            .Check(bytes => _ = HeaderReader.Read(bytes));
    // end snippet
}

[FailsOnPurpose("fuzzing")]
public class HeadersTests
{
    // snippet: fuzzing-headers
    [Fact]
    public void AnyHeaderReadsOrNone() =>
        ForAll(Headers()).Check(header => _ = HeaderReader.Read(header));

    /// <summary>
    /// Headers built whole: the magic bytes, then any count and size.
    /// </summary>
    static Domain<byte[]> Headers() =>
        Bytes().OfSize(2).Map(rest => (byte[])[0xCA, 0xFE, 0xBA, 0xBE, .. rest]);
    // end snippet
}

public class FuzzingPageTests
{
    [Fact]
    public void The_failure_is_the_fuzzing_pages() =>
        Failing.Capture("fuzzing", new Failing("headers", "Fuzzing.HeadersTests.AnyHeaderReadsOrNone", Seed: "0x1"));
}
