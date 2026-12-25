using System;
using Proptastic.Running;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Running;

/// <summary>
/// What a pass prints, under xUnit v3: the running test's output, which <c>dotnet test</c> shows,
/// as it shows none of a test's console.
/// </summary>
public class TestOutputTests
{
    [Fact]
    public void A_pass_s_lines_go_to_the_running_test_s_output()
    {
        ForAll(Integers().AtLeast(0).AtMost(3)).Check(number => Assert.True(number >= 0), "Few");
        Assert.Contains("Few", Output(), StringComparison.Ordinal);
        Assert.Contains(".Exhaustively()", Output(), StringComparison.Ordinal);
    }

    [Fact]
    public void Each_line_written_is_one_line_of_the_output()
    {
        var writer = TestOutput.Running()!;
        writer.Write("first\r\nsec");
        writer.Write("ond\n");
        writer.WriteLine("third");
        writer.Flush();
        Assert.Equal("first\nsecond\nthird\n", Output().ReplaceLineEndings("\n"));
    }

    private static string Output() => TestContext.Current.TestOutputHelper!.Output;
}
