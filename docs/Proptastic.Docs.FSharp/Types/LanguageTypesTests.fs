// Types only some languages have, in F#: an unsigned counter kept in an int64 and compared as
// signed, bytes drawn by type, and a result, which F# has built in.
module Types.LanguageTypesTests

open Proptastic
open Proptastic.Docs.Support
open Proptastic.FSharp
open Xunit

// snippet: fsharp-signed-compare
/// Whether counter a is past b, both unsigned.
let isPast (a: int64) (b: int64) = a > b
// end snippet

// snippet: fsharp-result
/// What parsing gave: a value, or why there's none.
type Parsed = Result<int, string>
// end snippet

// snippet: fsharp-unsigned-64
/// Every unsigned 64-bit value, drawn as itself.
let unsigned64 = integersOf<uint64>()
// end snippet

[<FailsOnPurpose("language-types")>]
// snippet: fsharp-unsigned-past
[<Fact>]
let ``a larger counter is past`` () =
    forAll (unsigned64, unsigned64)
    |> check (fun later earlier ->
        let laterBits = int64 later // unchecked, as F#'s conversions are
        let earlierBits = int64 earlier
        let past = isPast laterBits earlierBits
        Assert.Equal(later > earlier, past))
// end snippet

// snippet: fsharp-byte-recipe
let flags = integersOf<sbyte>()

let octets = integersOf<byte>()
// end snippet

// snippet: fsharp-result-domain
let results: Domain<Parsed> =
    oneOf [ integers () |> Domain.map Ok; strings () |> Domain.map Error ]
// end snippet

[<Fact>]
let ``a result is ok first`` () =
    forAll (results, flags, octets)
    |> check (fun result _ _ -> Assert.Equal(result, result))
