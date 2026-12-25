using Proptastic.Report;
using Xunit;

namespace Proptastic.Tests.Report;

/// <summary>Items too wide for a line, one a line: still source C# compiles, so a pin pastes.</summary>
public class BrokenTests
{
    private static readonly Spelled[] Three = [new Text("\"alpha\""), new Text("\"beta\""), new Text("\"gamma\"")];

    [Fact]
    public void A_broken_call_has_no_comma_after_its_last_argument() =>
        Assert.Equal(
            """
            .Example(
                "alpha",
                "beta",
                "gamma"
            )
            """.ReplaceLineEndings("\n"),
            new Items(".Example(", Three, ")").Rendered(0, 0, 10));

    [Fact]
    public void A_broken_collection_keeps_a_comma_after_its_last_item() =>
        Assert.Equal(
            """
            [
                "alpha",
                "beta",
                "gamma",
            ]
            """.ReplaceLineEndings("\n"),
            new Items("[", Three, "]").Rendered(0, 0, 10));

    [Fact]
    public void A_broken_record_puts_its_brace_under_its_name_with_no_space_after_the_open() =>
        Assert.Equal(
            """
            Point {
                X = 3,
                Name = "alpha",
            }
            """.ReplaceLineEndings("\n"),
            new Items("Point { ", [new Field("X = ", new Text("3")), new Field("Name = ", new Text("\"alpha\""))], " }")
                .Rendered(0, 0, 10));
}
