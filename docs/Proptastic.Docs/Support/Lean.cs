// The Lean models a page follows, built by `lake build` in models/lean. CI on Linux builds them and
// says so with PROPTASTIC_TEST_LEAN=1, so there the tests that follow them never skip; elsewhere
// they're reported skipped, as proptastic itself would skip them, unbuilt, outside CI.
namespace Proptastic.Docs.Support;

/// <summary>Whether the tests are given the Lean models, built.</summary>
internal static class LeanModels
{
    /// <summary>Why a test that follows a Lean model was skipped.</summary>
    internal const string Skipped = "PROPTASTIC_TEST_LEAN isn't 1: run `lake build` in models/lean, then set it";

    /// <summary>Whether the Lean models are built and the tests told so.</summary>
    internal static bool Built => Environment.GetEnvironmentVariable("PROPTASTIC_TEST_LEAN") == "1";
}

/// <summary>Skips the test it marks, or each test of the class it marks, unless the tests are given the Lean models.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
internal sealed class NeedsLeanAttribute : Xunit.v3.BeforeAfterTestAttribute
{
    public override void Before(System.Reflection.MethodInfo methodUnderTest, Xunit.v3.IXunitTest test) =>
        Xunit.Assert.SkipUnless(LeanModels.Built, LeanModels.Skipped);
}
