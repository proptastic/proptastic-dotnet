// Health checks: a domain of documents too large to draw, a credential slow to draw and its fix,
// and a price whose outcome a cache changes from one run to the next.
using Proptastic.Docs.Support;
using Xunit;
using static Proptastic.Properties;

namespace Health;

public class HealthChecksTests
{
    // snippet: health-large
    [Fact, FailsOnPurpose("health-checks")]
    public void ADocumentSurvivesARoundTrip()
    {
        ForAll(Strings().OfLength(AtLeast(11_000)))
            .Check(text =>
                Assert.Equal(text, Document.Parse(Document.Format(text))));
    }
    // end snippet

    // snippet: health-slow
    [Fact, FailsOnPurpose("health-checks")]
    public void ACredentialMatchesItsPassword()
    {
        ForAll(Strings().OfLength(AtMost(20)).Map(Credential.Of))
            .Check(stored => Assert.True(stored.Matches(stored.Password)));
    }
    // end snippet

    // snippet: health-slow-fixed
    [Fact]
    public void APasswordMatchesItsCredential()
    {
        ForAll(Strings().OfLength(AtMost(20)))
            .Check(password =>
                Assert.True(Credential.Of(password).Matches(password)));
    }
    // end snippet

    // snippet: nondeterministic
    [Fact, FailsOnPurpose("health-checks")]
    public void AnOrderIsPricedBelowItsTotal()
    {
        var totals = Integers().AtLeast(10).AtMost(10_000);
        ForAll(Strings().OfLength(12), totals)
            .Check((order, total) =>
                Assert.True(Orders.Priced(order, total) < total));
    }
    // end snippet
}

public class HealthChecksPageTests
{
    private const string Test = "Health.HealthChecksTests.";

    [Fact]
    public void The_warnings_are_the_health_checks_pages() =>
        Passing.Capture(
            "health-checks",
            new Failing("slow", Test + "ACredentialMatchesItsPassword"),
            new Failing("nondeterministic", Test + "AnOrderIsPricedBelowItsTotal"));
}
