/// The benchmark's scenarios in F#, by the names every edition of proptastic gives them.
module Proptastic.Bench.FSharp.Program

open System
open Proptastic.Bench
open Proptastic.FSharp

/// The seed every scenario draws from, so two runs time the same work.
[<Literal>]
let Seed = 0x5eedUL

let private holds held =
    if not held then
        failwith "it doesn't hold"

/// How many characters a text has, counted as Unicode's.
let private runes (text: string) = Seq.length (text.EnumerateRunes())

let private integer () =
    forAll (integers ())
    |> withId "integer"
    |> seed Seed
    |> check (fun n -> holds (n = n + 0))

/// As many properties as a large project has, one try each: what each costs besides its tries.
let private suite () =
    for index in 0..299 do
        forAll (integers ())
        |> withId $"suite-{index}"
        |> seed Seed
        |> tries 1
        |> check (fun n -> holds (n = n + 0))

let private fourIntegers () =
    forAll (integers (), integers (), integers (), integers ())
    |> withId "integers"
    |> seed Seed
    |> check (fun a b c d -> holds ((a ^^^ b ^^^ c ^^^ d) = (d ^^^ c ^^^ b ^^^ a)))

let private list () =
    forAll (lists (integers ()))
    |> withId "list"
    |> seed Seed
    |> check (fun list -> holds (List.length (List.sort list) = List.length list))

let private string () =
    forAll (strings ())
    |> withId "string"
    |> seed Seed
    |> check (fun text -> holds (runes text <= text.Length))

let private listOfStrings () =
    forAll (lists (strings ()))
    |> withId "strings"
    |> seed Seed
    |> check (fun texts -> holds (texts |> List.forall (fun text -> text.Length <= (String.Concat texts).Length)))

let private pattern () =
    forAll (strings () |> Domain.matching "[a-z]{1,8}@[a-z]{1,8}\\.(com|org)")
    |> withId "pattern"
    |> seed Seed
    |> check (fun address -> holds (address.Contains '@'))

let private mapped () =
    forAll (integers () |> Domain.map (fun n -> [ n; n ]))
    |> withId "map"
    |> seed Seed
    |> check (fun pair -> holds (pair.Length = 2))

let private filtered () =
    forAll (integers () |> Domain.filter (fun n -> n % 2 = 0))
    |> withId "filter"
    |> seed Seed
    |> check (fun n -> holds (n % 2 = 0))

let private assumed () =
    forAll (integers ())
    |> withId "assume"
    |> seed Seed
    |> check (fun n ->
        assume (n % 2 = 0)
        holds (n % 2 = 0))

let private counter invariant bound =
    steps (fun () -> ref 0L)
    |> Steps.step "add" (integersOf<int64>() |> Domain.atLeast 0L |> Domain.atMost 9L) (fun total n ->
        total.Value <- total.Value + n)
    |> Steps.step "clear" () (fun total -> total.Value <- 0L)
    |> Steps.invariant invariant (fun total -> bound total.Value)
    |> forAll
    |> seed Seed
    |> check ()

/// What a shop took and gave back.
type private Purchase() =
    member val Paid = 0L with get, set
    member val Refunded = 0L with get, set

let private shop most =
    let gold = integersOf<int64>() |> Domain.atLeast 1L |> Domain.atMost most

    steps (fun () -> Purchase())
    |> Steps.step "pay" gold (fun purchase paid ->
        assume (purchase.Paid + paid <= most * 4L)
        purchase.Paid <- purchase.Paid + paid)
    |> Steps.step "refund" gold (fun purchase back ->
        if back <= purchase.Paid - purchase.Refunded then
            purchase.Refunded <- purchase.Refunded + back)
    |> Steps.invariant "never refund more than was paid" (fun shop -> shop.Refunded <= shop.Paid)
    |> forAll
    |> seed Seed
    |> inEveryState (fun shop -> shop.Paid, shop.Refunded)
    |> limit 100_000_000
    |> check ()

let private shrinkInteger () =
    forAll (integers ())
    |> withId "shrink-integer"
    |> seed Seed
    |> check (fun n -> holds (n < 1_000))

let private shrinkList () =
    forAll (lists (integers ()))
    |> withId "shrink-list"
    |> seed Seed
    |> check (fun list -> holds (List.sumBy int64 list < 1_000L))

let private shrinkString () =
    forAll (strings ())
    |> withId "shrink-string"
    |> seed Seed
    |> check (fun text -> holds (runes text < 5))

let private scenarios =
    [|
        Scenario.Passes("integer", integer)
        Scenario.Passes("integers", fourIntegers)
        Scenario.Passes("list", list)
        Scenario.Passes("string", string)
        Scenario.Passes("strings", listOfStrings)
        Scenario.Passes("pattern", pattern)
        Scenario.Passes("map", mapped)
        Scenario.Passes("filter", filtered)
        Scenario.Passes("assume", assumed)
        Scenario.Passes("steps", (fun () -> counter "never below 0" (fun total -> total >= 0L)))
        Scenario.Passes("every-state", (fun () -> shop 5L))
        Scenario.Passes("suite", suite)
        Scenario.FailsOn("shrink-integer", shrinkInteger)
        Scenario.FailsOn("shrink-list", shrinkList)
        Scenario.FailsOn("shrink-string", shrinkString)
        Scenario.FailsOn("shrink-steps", (fun () -> counter "under 20" (fun total -> total < 20L)))
        Scenario("every-state-100", false, true, (fun () -> shop 100L))
    |]

[<EntryPoint>]
let main asked = Bench.Run(scenarios, asked)
