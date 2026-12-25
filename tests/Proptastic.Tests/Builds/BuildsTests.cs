using System.IO;
using Xunit;
using static Proptastic.Tests.Contract.Contract;

namespace Proptastic.Tests.Builds;

/// <summary>
/// The library's two builds, .NET 10's and .NET Standard 2.1's (Unity's), held to one transcript,
/// transcript.txt, which Transcript writes: `just test` checks .NET 10's build against it, `just
/// test-portable` the other's on .NET 10, and unity/tests the other's in Unity's editor, on Mono.
/// Where it differs, the build's own is in tests/Proptastic.Tests/bin to read the diff against.
/// </summary>
public class BuildsTests
{
#if PROPTASTIC_PORTABLE
    private const string Build = "portable";
#else
    private const string Build = "net10";
#endif

    [Fact]
    public void Both_builds_draw_shrink_and_write_as_the_transcript_says()
    {
        var written = Transcript.Write();
        if (written != Transcript.Read(PathOf("tests/Proptastic.Tests/Builds/transcript.txt")))
        {
            var mine = PathOf($"tests/Proptastic.Tests/bin/transcript-{Build}.txt");
            File.WriteAllText(mine, written);
            Assert.Fail($"the {Build} build's transcript differs from transcript.txt: read the diff with {mine}");
        }
    }
}
