using Proptastic.Docs.Support;
using Xunit;

namespace Nested;

public class RecursivePageTests
{
    [Fact]
    public void The_failures_are_the_recursive_pages() =>
        Failing.Capture(
            "recursive",
            new Failing("reads-back", "Nested.ExpressionsTests.WhatIsPrintedReadsBack"),
            new Failing("only-that-key", "Nested.SearchTreeTests.RemovingAKeyKeepsTheOthers"));
}
