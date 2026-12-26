// The F# twins of the reference pages' and the cheatsheet's failures: each mistake the library
// refuses, the failure output's layouts, and the cheatsheet's steps, captured as the C#'s are.
using Proptastic.Docs.Support;
using Xunit;

namespace Proptastic.Docs.FSharp;

public class ReferenceTests
{
    private const string Project = "Proptastic.Docs.FSharp";

    [Fact]
    public void The_refusals_are_the_errors_pages() =>
        Failing.Capture(
            "fsharp/errors",
            new("bounds", "Errors.ErrorsTests.a quantity is positive") { Project = Project },
            new("regex", "Errors.ErrorsTests.a code is not a word") { Project = Project },
            new("allow", "Errors.ErrorsTests.a list is allowed to be long") { Project = Project },
            new("any", "Errors.ErrorsTests.anything at all") { Project = Project },
            new("threads", "Errors.ErrorsTests.many hands on one list") { Project = Project });

    [Fact]
    public void The_failures_are_the_layouts() =>
        Failing.Capture(
            "fsharp/layout",
            new("shown-by-name", "Concepts.LayoutTests.keeps size named") { Project = Project, Shown = "sorting keeps every element" },
            new("a-long-order", "Concepts.LayoutTests.a long order stays under a million") { Project = Project },
            new("a-name", "Concepts.LayoutTests.a name has no control characters") { Project = Project });

    [Fact]
    public void The_failures_are_the_cheatsheets() =>
        Failing.Capture(
            "fsharp/cheatsheet",
            new("steps", "Cheatsheet.StepsTests.the bank keeps its books") { Project = Project },
            new("threads", "Cheatsheet.StepsTests.each next is new") { Project = Project });
}
