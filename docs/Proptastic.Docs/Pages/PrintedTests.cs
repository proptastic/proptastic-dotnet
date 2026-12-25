// What a page keeps of a run's failure: the time the test took is left out, however long it was,
// so a slow machine prints what a page shows.
using Proptastic.Docs.Support;
using Xunit;

namespace Proptastic.Docs.Pages;

public class PrintedTests
{
    private const string Test = "Sorting.Tests.SortTests.SortKeepsSize";

    [Theory]
    [InlineData("374ms")]
    [InlineData("1s 027ms")]
    [InlineData("1m 02s 003ms")]
    [InlineData("1h 00m 02s 003ms")]
    public void The_time_a_test_took_is_left_out(string taken)
    {
        var printed = $"failed {Test} ({taken})\n  the failure\n  from Proptastic.Docs.dll\n";
        Assert.Equal($"failed {Test}\n  the failure\n", Printed.Failure(printed, Test));
    }
}
