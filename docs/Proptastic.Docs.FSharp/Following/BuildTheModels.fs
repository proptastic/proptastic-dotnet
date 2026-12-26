// The models this project follows built before its tests, from F#: TLC's graph beside each spec in
// models/tla, and the Lean models in models/lean built; and a test that fails when a graph has
// drifted from its spec.
module Following.BuildTheModels

open Proptastic
open Proptastic.Docs.Support
open Xunit

// snippet: fsharp-models-build
/// Writes each spec's graph and runs lake build in models/lean:
/// dotnet test --filter-class '*BuildTheModels' --explicit only.
[<Fact(Explicit = true)>]
let ``build the models`` () = Models.Build()

/// Fails when a spec's graph isn't the one TLC dumps from it now.
[<Fact; NeedsTlc>]
let ``each graph is its spec's`` () = Models.Check()
// end snippet
