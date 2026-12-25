/// A page's property that fails on purpose runs only where PROPTASTIC_DOCS_FAILING=1, so a plain
/// `dotnet test` passes: Proptastic.Docs runs it alone in a child process, where it fails as the
/// page says, as it does the C#'s.
namespace Proptastic.Docs.Support

open System
open Xunit
open Xunit.v3

/// Skips the test it marks unless the docs' failures are being captured.
[<AttributeUsage(AttributeTargets.Class ||| AttributeTargets.Method)>]
type FailsOnPurposeAttribute(page: string) =
    inherit BeforeAfterTestAttribute()

    override _.Before(_, _) =
        if
            Environment.GetEnvironmentVariable "PROPTASTIC_DOCS_FAILING" <> "1"
        then
            Assert.Skip $"fails on purpose: the {page} shows its failure"
