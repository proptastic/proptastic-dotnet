// The guide's runs, each a step up from the one before: more tries, then other domains, a model
// that names its cases, and every year.
using Proptastic;
using Proptastic.Docs.Support;
using Xunit;
using static Proptastic.Properties;

namespace HowSure;

public static class LeapYears
{
    // snippet: how-sure-years
    /// <summary>Years from 1 to 3,000.</summary>
    public static Integers<int> Years() => Integers().AtLeast(1).AtMost(3_000);

    /// <summary>The leap-year rule's model: leap or common.</summary>
    public static Model Rule() => Command("dotnet", "models/leap/LeapYear.dll");
    // end snippet

    /// <summary>
    /// The model with the rule's four cases as its outcomes.
    /// </summary>
    public static Model RuleByCase() =>
        Command("dotnet", "models/leap/LeapYear.dll", "cases");

    // snippet: how-sure-this-century
    /// <summary>The years the app is used in: this century's.</summary>
    public static Integers<int> YearsThisCentury() =>
        Integers().AtLeast(2001).AtMost(2099);
    // end snippet

    // snippet: how-sure-edges
    /// <summary>
    /// Years from 1 to 3,000, with the rule's edges drawn one try in 8.
    /// </summary>
    public static Domain<int> YearsAndCenturies() =>
        Years().Edges(100, 400, 1900, 2000);
    // end snippet
}

// The rule is wrong on purpose, so each run that follows it may fail, and passes only with the
// page's seed: the page's runs take it, and its tries.
[FailsOnPurpose("calendar")]
public class CalendarTests
{
    // snippet: how-sure-follows
    [Fact]
    public void CalendarFollowsTheModel()
    {
        ForAll(LeapYears.Years()).Follows(LeapYears.Rule(), Calendar.IsLeap);
    }
    // end snippet

    // snippet: how-sure-this-century-test
    [Fact]
    public void ThisCentury()
    {
        ForAll(LeapYears.YearsThisCentury())
            .Tries(1_000)
            .Follows(LeapYears.Rule(), Calendar.IsLeap);
    }
    // end snippet

    // snippet: how-sure-by-rule
    [Fact]
    public void ThisCenturyByRule()
    {
        ForAll(LeapYears.YearsThisCentury())
            .Tries(1_000)
            .Follows(LeapYears.RuleByCase(), Calendar.IsLeap);
    }
    // end snippet

    // snippet: how-sure-every-case
    [Fact]
    public void EveryCase()
    {
        // snippet: every-case
        ForAll(LeapYears.YearsAndCenturies())
            .Tries(1_000)
            .Follows(LeapYears.RuleByCase(), Calendar.IsLeap);
        // end snippet
    }
    // end snippet

    [Fact]
    public void EveryCaseFixed()
    {
        ForAll(LeapYears.YearsAndCenturies())
            .Tries(1_000)
            .Follows(LeapYears.RuleByCase(), FixedCalendar.IsLeap);
    }

    // snippet: how-sure-every-year
    [Fact]
    public void EveryYear()
    {
        ForAll(LeapYears.Years())
            .Exhaustively()
            .Follows(LeapYears.Rule(), FixedCalendar.IsLeap);
    }
    // end snippet
}

public class HowSurePageTests
{
    private const string Follows = "HowSure.CalendarTests.CalendarFollowsTheModel";

    private static Failing Tried(string name, string tries, string test = Follows) =>
        new(name, test, "0x5eed") { Under = new Dictionary<string, string> { ["PROPTASTIC_TRIES"] = tries } };

    [Fact]
    public void The_passes_are_the_how_sure_pages() =>
        Passing.Capture(
            "calendar-passes",
            Tried("ten-tries", "10") with { Coloured = true },
            Tried("a-hundred-tries", "100") with { Coloured = true },
            Tried("a-thousand-tries", "1000"),
            Tried("a-thousand-tries-explained", "1000") with
            {
                Under = new Dictionary<string, string> { ["PROPTASTIC_TRIES"] = "1000", ["PROPTASTIC_EXPLAIN"] = "1" },
            },
            new Failing("this-century", "HowSure.CalendarTests.ThisCentury", "0x5eed"),
            new Failing("every-case-fixed", "HowSure.CalendarTests.EveryCaseFixed", "0x5eed"),
            new Failing("every-year", "HowSure.CalendarTests.EveryYear", "0x5eed"));

    [Fact]
    public void The_failures_are_the_how_sure_pages() =>
        Failing.Capture(
            "calendar",
            Tried("ten-thousand-tries", "10000"),
            new Failing("this-century-by-rule", "HowSure.CalendarTests.ThisCenturyByRule", "0x5eed"),
            new Failing("every-case", "HowSure.CalendarTests.EveryCase", "0x5eed") { Coloured = true });
}
