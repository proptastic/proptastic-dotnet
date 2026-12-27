// A capture reads `dotnet test`'s own lines, which the .NET CLI translates into the language its
// environment names. So a run under a German culture and UI language must print what a page shows,
// byte for byte, or a reader on such a machine couldn't write the docs' captures again.
using Xunit;

namespace Proptastic.Docs.Support;

public class ChildTests
{
    private static readonly Dictionary<string, string> German = new()
    {
        ["LANG"] = "de_DE.UTF-8",
        ["LC_ALL"] = "de_DE.UTF-8",
        ["DOTNET_CLI_UI_LANGUAGE"] = "de",
    };

    [Fact]
    public void A_capture_under_a_german_environment_is_the_pages()
    {
        var property = new Failing("first", "Sorting.Tests.SortTests.SortKeepsSize") { Project = "SortingFirst", Under = German };

        var printed = Child.Run(property);
        var block = Printed.Failure(printed, property.Test);

        Assert.True(block is not null, $"it didn't fail alone in German, as dotnet test printed it:\n{printed}");
        var page = DocsFolder.Read(Path.Combine(DocsFolder.Output, "quickstart", "first.txt"));
        Assert.Equal(page, Printed.Masked(block!));
    }
}
