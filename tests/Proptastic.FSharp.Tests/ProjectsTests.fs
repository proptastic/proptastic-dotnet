/// An F# test project's folder, the one its .fsproj is in: where a model command's relative path
/// starts and the corpus goes, as a C# project's .csproj folder is, never the build's output.
module Proptastic.FSharp.Tests.ProjectsTests

open System.Collections.Generic
open System.IO
open System.Reflection
open Proptastic.FSharp
open Proptastic.Files
open Proptastic.Running
open Xunit

let private assemblyFolder =
    Folders.AssemblyFolder(Assembly.GetExecutingAssembly())

/// This project's folder, the one Proptastic.FSharp.Tests.fsproj is in.
let private project = Path.GetFullPath __SOURCE_DIRECTORY__

/// The file a check called here is called in, as proptastic reads it from the stack.
let private calledIn () =
    let struct (_, file, _) = Caller.at ()
    file

[<Fact>]
let ``the project is the nearest folder above the file with an fsproj`` () =
    Assert.True(File.Exists(Path.Combine(project, "Proptastic.FSharp.Tests.fsproj")))
    Assert.Equal(project, Projects.Of(calledIn (), assemblyFolder))

[<Fact>]
let ``the corpus is beside the fsproj`` () =
    use _ = Settings.Within(Dictionary(dict [ "PROPTASTIC_CORPUS", "" ]))
    let found = Projects.Of(calledIn (), assemblyFolder)

    Assert.Equal(
        Path.Combine(project, ".proptastic", "corpus"),
        Folders.Corpus(found, Folders.Kept(assemblyFolder, found))
    )

/// The leap-year model this repository builds, tests/LeapModel, by its path from this project's
/// folder.
let private leapFromProject =
    Assembly.GetExecutingAssembly().GetCustomAttributes<AssemblyMetadataAttribute>()
    |> Seq.find (fun said -> said.Key = "LeapModel")
    |> fun said -> Path.GetRelativePath(project, said.Value).Replace('\\', '/')

[<Fact>]
let ``a model command's relative path is from the fsproj's folder`` () =
    Assert.StartsWith("../LeapModel/", leapFromProject)

    forAll (integers () |> Domain.atLeast 1 |> Domain.atMost 3_000)
    |> seed 0x5eedUL
    |> follows (command "dotnet" [ leapFromProject ], fun year -> System.DateTime.IsLeapYear year)
