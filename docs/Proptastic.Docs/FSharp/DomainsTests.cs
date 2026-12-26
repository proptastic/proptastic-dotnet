// The F# twins of the domains guide's captures: its own failures, the health checks it shows from
// the health checks page's F#, and a type from another library, each run alone and captured as the
// C#'s are, under `docs/output/fsharp/<page>/`.
using Proptastic.Docs.Support;
using Xunit;

namespace Proptastic.Docs.FSharp;

public class DomainsTests
{
    private const string Project = "Proptastic.Docs.FSharp";

    /// <summary>The domains guide's failures, every one in this call, as the folder is one page's.</summary>
    [Fact]
    public void The_failures_are_the_domains_pages() =>
        Failing.Capture(
            "fsharp/domains",
            new Failing("trade-value", "Desk.DomainsTests.a trade's value is its quantity times its price") { Project = Project },
            new Failing("health-round-lots", "Concepts.HealthChecksTests.a round lot is a whole number of hundreds") { Project = Project },
            new Failing("assume-too-much", "Desk.DomainsTests.clamping into one value gives that value") { Project = Project },
            new Failing("health-large", "Concepts.HealthChecksTests.a document survives a round trip") { Project = Project });

    [Fact]
    public void The_failures_are_the_another_library_pages() =>
        Failing.Capture(
            "fsharp/another-library",
            new Failing("settles", "AnotherLibrary.AnotherLibraryTests.a trade settles on a weekday") { Project = Project },
            new Failing("fee", "AnotherLibrary.AnotherLibraryTests.a fee is never zero") { Project = Project });
}
