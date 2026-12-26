// Health checks in F#: a round lot drawn by a filter that throws most away, a domain of documents
// too large to draw, a credential slow to draw and its fix, and a price whose outcome a cache
// changes from one run to the next.
module Concepts.HealthChecksTests

open System.Collections.Generic
open System.Security.Cryptography
open Proptastic.Docs.Support
open Proptastic.FSharp
open Xunit

/// A password as a login keeps it: salted, then stretched by PBKDF2 over enough rounds that each
/// guess costs an attacker time, and so costs a draw time too. It keeps the password only so the
/// page's first property can check against it.
type Credential private (password: string, salt: byte array) =
    /// Enough rounds that drawing 100 takes over a second on a fast machine.
    static let rounds = 300_000

    static let stretched (password: string) (salt: byte array) =
        Rfc2898DeriveBytes.Pbkdf2(
            password,
            salt,
            rounds,
            HashAlgorithmName.SHA256,
            32
        )

    let hash = stretched password salt

    member _.Password = password

    static member Of password =
        Credential(password, RandomNumberGenerator.GetBytes 16)

    member _.Matches attempt =
        CryptographicOperations.FixedTimeEquals(hash, stretched attempt salt)

    override _.ToString() = $"Credential[{password}]"

/// A document format, which this page only needs to round-trip.
module Document =
    let format text = $"<doc>{text}</doc>"

    let parse (formatted: string) =
        formatted["<doc>".Length .. formatted.Length - "</doc>".Length - 1]

let quantities = integers () |> Domain.atLeast 1 |> Domain.atMost 10_000

let roundLotsByFilter =
    quantities |> Domain.filter (fun quantity -> quantity % 100 = 0)

// snippet: fsharp-health-round-lots
[<Fact; FailsOnPurpose("health-checks")>]
let ``a round lot is a whole number of hundreds`` () =
    forAll roundLotsByFilter |> check (fun lot -> Assert.Equal(0, lot % 100))
// end snippet

// snippet: fsharp-health-allowed
[<Fact>]
let ``a round lot by filter is a whole number of hundreds`` () =
    forAll roundLotsByFilter
    |> allow "filter" "this page shows the filter's cost"
    |> check (fun lot -> Assert.Equal(0, lot % 100))
// end snippet

// snippet: fsharp-health-large
[<Fact; FailsOnPurpose("health-checks")>]
let ``a document survives a round trip`` () =
    forAll (strings () |> Domain.ofLength (AtLeast 11_000))
    |> check (fun text ->
        Assert.Equal(text, Document.parse (Document.format text)))
// end snippet

// snippet: fsharp-health-slow
[<Fact; FailsOnPurpose("health-checks")>]
let ``a credential matches its password`` () =
    forAll (
        strings () |> Domain.ofLength (AtMost 20) |> Domain.map Credential.Of
    )
    |> check (fun stored -> Assert.True(stored.Matches stored.Password))
// end snippet

// snippet: fsharp-health-slow-fixed
[<Fact>]
let ``a password matches its credential`` () =
    forAll (strings () |> Domain.ofLength (AtMost 20))
    |> check (fun password ->
        Assert.True((Credential.Of password).Matches password))
// end snippet

let discounted = HashSet<string>()

// snippet: fsharp-discounted
/// An order's total, a tenth off the first time it's priced: the orders
/// discounted kept in a cache that outlives each call.
let priced order total =
    let first = lock discounted (fun () -> discounted.Add order)
    if first then total - total / 10 else total
// end snippet

// snippet: fsharp-nondeterministic
[<Fact; FailsOnPurpose("health-checks")>]
let ``an order is priced below its total`` () =
    let totals = integers () |> Domain.atLeast 10 |> Domain.atMost 10_000

    forAll (strings () |> Domain.ofLength 12, totals)
    |> check (fun order total -> Assert.True(priced order total < total))
// end snippet
