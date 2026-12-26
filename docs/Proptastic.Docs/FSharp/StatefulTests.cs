// The stateful testing and async guides' F#: Proptastic.Docs.FSharp's properties that fail on
// purpose, and the async fix's pass, each run alone and captured as the C#'s are, under
// `docs/output/fsharp/<page>/`.
using Proptastic.Docs.Support;
using Xunit;

namespace Proptastic.Docs.FSharp;

public class StatefulTests
{
    private const string Project = "Proptastic.Docs.FSharp";

    [Fact]
    public void The_failures_are_the_stateful_pages() =>
        Failing.Capture(
            "fsharp/stateful",
            // F#'s draws are keyed on its test's name: 0x2 and 0x1 shrink to alice's run, as the C#'s 0x5eed does.
            new("by-hand", "Books.StatefulBankTests.the bank keeps its books", "0x2") { Project = Project },
            new("pinned", "Books.StatefulBankTests.the bank keeps its books, pinned") { Project = Project },
            new("from-state", "Books.FromStateTests.a withdrawal the purse covers is paid") { Project = Project },
            new("as-values", "Books.OperationsTests.every operation keeps the books") { Project = Project },
            new("built", "Books.BuiltStepsTests.the bank keeps its books", "0x1") { Project = Project },
            new("built-pinned", "Books.BuiltStepsTests.the bank keeps its books, pinned") { Project = Project },
            new("handles", "Books.HandlesTests.accounts opened as needed keep the books") { Project = Project },
            new("handles-pinned", "Books.HandlesTests.accounts opened as needed keep the books, pinned") { Project = Project },
            new("handles-built", "Books.BuiltHandlesTests.accounts opened as needed keep the books") { Project = Project },
            new("handles-built-pinned", "Books.BuiltHandlesTests.accounts opened as needed keep the books, pinned") { Project = Project },
            new("handles-by-name", "Books.BuiltHandlesTests.a step by name takes the same reference") { Project = Project });

    [Fact]
    public void The_failures_are_the_async_pages() =>
        Failing.Capture(
            "fsharp/async-code",
            new("at-once", "Async.AsyncTests.takes at once keep the shelf") { Project = Project },
            new("pinned", "Async.AsyncTests.takes at once keep the shelf, pinned") { Project = Project });

    [Fact]
    public void The_pass_is_the_async_pages() =>
        Passing.Capture(
            "fsharp/async-code-passes",
            new Failing("fixed", "Async.FixedShelfTests.the fix keeps the shelf") { Project = Project });
}
