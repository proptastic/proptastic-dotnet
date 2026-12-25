// Domains and choices: digits that add up to ten or more, and the choices that drew them.
using Proptastic.Docs.Support;
using Xunit;
using static Proptastic.Properties;

namespace Concepts;

[FailsOnPurpose("choices")]
public class ChoicesTests
{
    // snippet: choices-digits
    [Fact]
    public void DigitsAddUpToUnderTen()
    {
        ForAll(Lists(Integers().AtLeast(0).AtMost(9)))
            .Check(digits => Assert.InRange(digits.Sum(), 0, 9));
    }
    // end snippet
}

public class ChoicesPageTests
{
    [Fact]
    public void The_failure_is_the_choices_pages() =>
        Failing.Capture("choices", new Failing("digits", "Concepts.ChoicesTests.DigitsAddUpToUnderTen"));
}

public class ChoicesFilesTests
{
    /// <summary>The counterexample's file, as the page's title names it.</summary>
    private const string Named = "Concepts.ChoicesTests_DigitsAddUpToUnderTen-";

    [Fact]
    public void The_choices_shown_are_what_a_run_saves()
    {
        var file = "";
        var saved = "";
        Child.Run(
            new Failing("choices", "Concepts.ChoicesTests.DigitsAddUpToUnderTen"),
            folder =>
            {
                file = Assert.Single(Directory.GetFiles(Path.Combine(folder, "counterexamples")));
                saved = File.ReadAllText(file);
            });
        Assert.StartsWith(Named, Path.GetFileName(file), StringComparison.Ordinal);
        DocsFolder.Hold(Path.Combine(DocsFolder.Output, "choices-files", "choices.txt"), saved, "output/choices-files/choices.txt");
    }
}
