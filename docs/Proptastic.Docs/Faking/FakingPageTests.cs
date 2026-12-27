// The testing-a-fake guide's failure, in C# and F#, each run alone and captured under
// `docs/output/faking/` and `docs/output/fsharp/faking/`.
using Proptastic.Docs.Support;
using Xunit;

namespace Proptastic.Docs.Faking;

public class FakingPageTests
{
    [Fact]
    public void The_failures_are_the_faking_pages() =>
        Failing.Capture(
            "faking",
            new Failing("rename", "Faking.FakeDiskTests.TheFakeDoesWhatTheRealDiskDoes"));

    [Fact]
    public void The_failures_are_the_fsharp_faking_pages() =>
        Failing.Capture(
            "fsharp/faking",
            new Failing("rename", "Faking.FakeDiskTests.the fake does what the real disk does") { Project = "Proptastic.Docs.FSharp" });
}
