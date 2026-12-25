namespace Proptastic.FSharp.Tests

open System
open System.Collections.Generic
open System.IO
open System.Threading
open Proptastic.Running
open Xunit.v3

/// Each test's own folders for what proptastic saves and reads back, as the C# tests' are: a
/// test never reads what another, or an earlier run, left.
module Own =
    let start () : IDisposable =
        let folder = Directory.CreateTempSubdirectory("proptastic-fsharp-test").FullName

        let settings =
            Dictionary<string, string>(
                dict
                    [
                        "PROPTASTIC_DIR", Path.Combine(folder, "run")
                        "PROPTASTIC_CORPUS", Path.Combine(folder, "corpus")
                    ]
            )

        let scope = Settings.Within settings

        { new IDisposable with
            member _.Dispose() =
                scope.Dispose()
                Directory.Delete(folder, true)
        }

[<AttributeUsage(AttributeTargets.Assembly)>]
type OwnFoldersAttribute() =
    inherit BeforeAfterTestAttribute()
    static let current = AsyncLocal<IDisposable>()

    override _.Before(_, _) = current.Value <- Own.start ()

    override _.After(_, _) =
        if not (isNull current.Value) then
            current.Value.Dispose()
            current.Value <- null

[<assembly: OwnFolders>]
do ()
