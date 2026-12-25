/// Where the F# docs' properties find their models: the C# docs' own, docs/Proptastic.Docs/models,
/// so the Lean models are built and checked once. A reader's project has its models beside it,
/// in models/, which proptastic finds without being told.
namespace Proptastic.Docs.Support

open System
open System.IO
open Xunit
open Xunit.v3

/// Points the tests at the C# docs' models, unless PROPTASTIC_MODELS already says where they are.
[<AttributeUsage(AttributeTargets.Assembly)>]
type SharedModelsAttribute() =
    inherit BeforeAfterTestAttribute()

    override _.Before(_, _) =
        if
            String.IsNullOrEmpty(
                Environment.GetEnvironmentVariable "PROPTASTIC_MODELS"
            )
        then
            let models =
                Path.Combine(
                    __SOURCE_DIRECTORY__,
                    "..",
                    "..",
                    "Proptastic.Docs",
                    "models"
                )

            Environment.SetEnvironmentVariable(
                "PROPTASTIC_MODELS",
                Path.GetFullPath models
            )

[<assembly: SharedModels>]
do ()

/// Skips the test it marks unless the tests are given the Lean models, built: CI on Linux builds
/// them and says so with PROPTASTIC_TEST_LEAN=1, as it does for the C# docs.
[<AttributeUsage(AttributeTargets.Class ||| AttributeTargets.Method)>]
type NeedsLeanAttribute() =
    inherit BeforeAfterTestAttribute()

    override _.Before(_, _) =
        Assert.SkipUnless(
            Environment.GetEnvironmentVariable "PROPTASTIC_TEST_LEAN" = "1",
            "PROPTASTIC_TEST_LEAN isn't 1: run `lake build` in models/lean, then set it"
        )
