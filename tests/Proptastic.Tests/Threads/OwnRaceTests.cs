using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Threads;

/// <summary>A counter declared in the tests' own assembly, as a test project may hold the code it tests: unguarded, and calling nothing of proptastic's.</summary>
public sealed class OwnLedger
{
    private int count;

    public int Bump() => ++count;
}

/// <summary>Code under test declared in the tests' own assembly is searched as code the tests reference is.</summary>
public class OwnRaceTests
{
    [Fact]
    public void A_plain_field_of_a_class_the_tests_declare_is_a_race_named_where_it_paused() =>
        Assert.Matches(
            @"paused before it writes OwnLedger\.count at OwnRaceTests\.cs:\d+",
            ThreadsTests.Failure(
                ForAll(Steps(() => new OwnLedger()).Step("bump", ledger => Record(ledger.Bump())))
                    .Threads(2)
                    .Example(Thread(Step("bump")), Thread(Step("bump")))
                    .Tries(0),
                "OwnField"));
}
