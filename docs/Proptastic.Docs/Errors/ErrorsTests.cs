// The errors reference: each mistake the library refuses, with what it says.
using Proptastic.Docs.Support;
using Xunit;
using static Proptastic.Properties;

namespace Errors;

[FailsOnPurpose("errors")]
public class ErrorsTests
{
    // snippet: error-bounds
    [Fact]
    public void AQuantityIsPositive()
    {
        var lots = Integers().AtLeast(10).AtMost(1);
        ForAll(lots).Check(lot => Assert.True(lot > 0));
    }
    // end snippet

    // snippet: error-regex
    [Fact]
    public void ACodeIsNotAWord()
    {
        ForAll(Strings().Matching("(?!word)[a-z]{4}"))
            .Check(code => Assert.NotEqual("word", code));
    }
    // end snippet

    // snippet: error-allow
    [Fact]
    public void SortingKeepsTheLength()
    {
        ForAll(Lists(Integers()))
            .Allow("size", "long lists are the point")
            .Check(numbers => Assert.Equal(numbers.Count, numbers.Order().Count()));
    }
    // end snippet

    // snippet: error-any
    [Fact]
    public void AnythingAtAll()
    {
        ForAll(Any<object>()).Check(thing => Assert.NotNull(thing));
    }
    // end snippet

    // snippet: error-threads
    [Fact]
    public void ManyHandsOnOneList()
    {
        var adds = Steps(() => new List<int>()).Step("add", list => list.Add(1));
        ForAll(adds).Threads(16).Check();
    }
    // end snippet
}

public class ErrorsPageTests
{
    [Fact]
    public void The_refusals_are_the_errors_pages() =>
        Failing.Capture(
            "errors",
            new Failing("bounds", "Errors.ErrorsTests.AQuantityIsPositive"),
            new Failing("regex", "Errors.ErrorsTests.ACodeIsNotAWord"),
            new Failing("allow", "Errors.ErrorsTests.SortingKeepsTheLength"),
            new Failing("any", "Errors.ErrorsTests.AnythingAtAll"),
            new Failing("threads", "Errors.ErrorsTests.ManyHandsOnOneList"));
}
