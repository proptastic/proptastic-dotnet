// A page's property that fails on purpose runs only where `PROPTASTIC_DOCS_FAILING=1`, so a plain
// `dotnet test` passes: its class or its test is marked with this, above the snippet the page shows. Its page's
// test runs it alone in a child process (Child), where it fails as the page says.
using System.Reflection;
using Xunit;
using Xunit.v3;

namespace Proptastic.Docs.Support;

/// <summary>Skips the test it marks, or each test of the class it marks, unless the docs' failures are being captured.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
internal sealed class FailsOnPurposeAttribute(string page) : BeforeAfterTestAttribute
{
    /// <summary>Whether this run captures the failures: only the child process a page's test starts.</summary>
    internal static bool Capturing => Environment.GetEnvironmentVariable("PROPTASTIC_DOCS_FAILING") == "1";

    public override void Before(MethodInfo methodUnderTest, IXunitTest test)
    {
        if (!Capturing)
        {
            Assert.Skip($"fails on purpose: the {page} shows its failure");
        }
    }
}
