namespace Proptastic.FSharp

open System
open System.Collections.Generic
open System.Reflection
open System.Threading.Tasks
open Microsoft.FSharp.Linq.RuntimeHelpers
open Microsoft.FSharp.Quotations
open Microsoft.FSharp.Reflection
open Proptastic
open Proptastic.FSharp

/// The words a property is made, run and outcome with: <c>open Proptastic.FSharp</c> brings
/// them. What refines a domain is in <see cref="Domain"/>, and what builds steps in <see cref="Steps"/>.
[<AutoOpen>]
module Words =

    /// <summary>What <c>check</c> calls, so a check that returns neither a bool nor nothing doesn't compile: only proptastic's own code calls it.</summary>
    [<ComponentModel.EditorBrowsable(ComponentModel.EditorBrowsableState.Never)>]
    let inline checkReturns (witness: ^W) (outcome: ^R) =
        ((^W or ^R): (static member BoolOrUnit: ^R * ^W -> unit) (outcome, witness))

    /// <summary>What <c>checkAsync</c> calls, so a check that returns no task or async doesn't compile: only proptastic's own code calls it.</summary>
    [<ComponentModel.EditorBrowsable(ComponentModel.EditorBrowsableState.Never)>]
    let inline checkAwaits (witness: ^W) (outcome: ^R) =
        ((^W or ^R): (static member TaskOrAsync: ^R * ^W -> Task) (outcome, witness))

    /// <summary>What <c>forAll</c> calls, finding its form by the type of what it's given: only proptastic's own code calls it.</summary>
    [<ComponentModel.EditorBrowsable(ComponentModel.EditorBrowsableState.Never)>]
    // Unannotated, as a return type said would have F# settle the overload where it's defined.
    let inline forAllOf (witness: ^W) (domains: ^D) =
        ((^W or ^D): (static member Of: ^D * ^W -> ^P) (domains, witness))

    /// <summary>
    /// A property of one draw from each domain, <c>forAll (lists (integers ()))</c>, or of a
    /// tuple of up to six, <c>forAll (lists (integers ()), integers ())</c>; or of steps.
    /// </summary>
    /// <example><code lang="fsharp">
    /// forAll (lists (integers ()))
    /// |> check (fun xs -> List.length (List.rev xs) = List.length xs)
    /// </code></example>
    let inline forAll domains =
        forAllOf Unchecked.defaultof<ForAll> domains

    /// <summary>
    /// Runs the property now: <c>check (fun xs -> …)</c> with a check that asserts, or one that
    /// returns whether it holds, false failing the try; <c>check ()</c> for steps.
    /// </summary>
    /// <example><code lang="fsharp">
    /// forAll (strings ())
    /// |> check (fun text -> (text + text).Length = 2 * text.Length)
    /// </code></example>
    let inline check (check: ^F) (property: ^P) =
        checkReturns Unchecked.defaultof<ACheckReturns> ((^P: (member Check: ^F -> ^R) (property, check)))

    /// <summary>Runs the property now with a check that awaits, a <c>task { }</c> or an <c>async { }</c>: the task it returns ends with the run.</summary>
    let inline checkAsync (check: ^F) (property: ^P) =
        checkAwaits Unchecked.defaultof<ACheckAwaits> ((^P: (member CheckAsync: ^F -> ^R) (property, check)))

    /// <summary>Runs the property now as the laws of equality: reflexive, symmetric, transitive, and equal values' hash codes equal.</summary>
    let checkEquals (property: Property<'T>) = property.CheckEquals()

    /// <summary>Runs the property now as the laws of the values' own order, <c>compare</c>'s.</summary>
    let checkOrdering (property: Property<'T>) = property.CheckOrdering()

    /// <summary>Runs the property now as the laws of <paramref name="comparer"/>'s order.</summary>
    let checkOrderingBy (comparer: 'T -> 'T -> int) (property: Property<'T>) = property.CheckOrdering comparer

    /// <summary>An input to check before any random try, as a failure's pin writes it: <c>example [0; 0]</c>; a tuple for several draws; a list of steps for steps.</summary>
    let inline example (value: ^V) (property: ^P) : ^P =
        (^P: (member Example: ^V -> ^P) (property, value))

    /// <summary>Inputs to check before any random try, in order.</summary>
    let inline examples (values: ^V) (property: ^P) : ^P =
        (^P: (member Examples: ^V -> ^P) (property, values))

    /// <summary>Where the example before came from: <c>example "a\tb" |> via "issue 123"</c>.</summary>
    let inline via (text: string) (property: ^P) : ^P =
        (^P: (member Via: string -> ^P) (property, text))

    /// <summary>The seed the random tries are drawn from: <c>seed 0x5eedUL</c>. <c>PROPTASTIC_SEED</c> wins over it.</summary>
    let inline seed (value: uint64) (property: ^P) : ^P =
        (^P: (member Seed: uint64 -> ^P) (property, value))

    /// <summary>How many random tries to make: 100 unless said. <c>PROPTASTIC_TRIES</c> wins over it.</summary>
    let inline tries (count: int) (property: ^P) : ^P =
        (^P: (member Tries: int -> ^P) (property, count))

    /// <summary>The key of the property's corpus, in place of its test's name: the vocabulary's <c>id</c>, which would hide F#'s own.</summary>
    let inline withId (name: string) (property: ^P) : ^P =
        (^P: (member Id: string -> ^P) (property, name))

    /// <summary>Every value the draws can take, once each, in place of random tries.</summary>
    let inline exhaustively (property: ^P) : ^P =
        (^P: (member Exhaustively: unit -> ^P) property)

    /// <summary>
    /// Runs a stateful test's steps to every state they can reach, in place of random tries, so a
    /// pass has checked them all. <c>state</c> gives all that the next step depends on, as a value
    /// with equality, such as a record or a tuple, and tells one state from another. A model with
    /// too many states fails, as does one whose <c>state</c> leaves something out.
    /// </summary>
    /// <example><code lang="fsharp">
    /// steps (fun () -> ref false)
    /// |> Steps.step "press" () (fun on -> on.Value &lt;- not on.Value)
    /// |> forAll
    /// |> inEveryState (fun on -> on.Value)
    /// |> check ()
    /// </code></example>
    let inEveryState (state: 'State -> 'Key) (property: StatefulProperty<'State>) = property.InEveryState state

    /// <summary><c>inEveryState</c> by another name: for all lamps, omnistatewise.</summary>
    let omnistatewise (state: 'State -> 'Key) (property: StatefulProperty<'State>) = property.Omnistatewise state

    /// <summary>
    /// The most runs <c>inEveryState</c> may take to visit every state, in place of 100,000. It may
    /// take as many again, up to 100,000, to check that runs to one state go on alike. A failure
    /// that ran out says how many states it reached.
    /// </summary>
    /// <example><code lang="fsharp">
    /// steps (fun () -> ref 0)
    /// |> Steps.step "turn" (integers () |> Domain.atLeast 0 |> Domain.atMost 9) (fun at by ->
    ///     at.Value &lt;- (at.Value + by) % 40)
    /// |> forAll
    /// |> inEveryState (fun at -> at.Value)
    /// |> limit 400_000
    /// |> check ()
    /// </code></example>
    let limit (runs: int) (property: StatefulProperty<'State>) = property.Limit runs

    /// <summary>A health check that's fine for this property, and why: <c>allow "filter" "most strings aren't dates"</c>.</summary>
    let inline allow (check: string) (why: string) (property: ^P) : ^P =
        (^P: (member Allow: string * string -> ^P) (property, check, why))

    /// <summary>
    /// An outcome of the model the property follows that its draws can't reach, and why:
    /// <c>unreachable "breach" "these orders are all far below the limit"</c>. A pass prints the
    /// reason, and fails if the outcome comes up.
    /// </summary>
    let inline unreachable (outcome: string) (reason: string) (property: ^P) : ^P =
        (^P: (member Unreachable: string * string -> ^P) (property, outcome, reason))

    /// <summary>
    /// Runs the property now against a model: a model and what the code answers for each try,
    /// <c>follows (lean "Counter", Ops.counts)</c>. Each try's answer must be the model's, and
    /// every outcome the model names must come up, or be said <c>unreachable</c>.
    /// </summary>
    /// <example><code lang="fsharp">
    /// forAll (lists (any&lt;Op&gt; ()))
    /// |> follows (lean "Counter", Ops.counts)
    /// </code></example>
    let inline follows (model: ^M) (property: ^P) : unit =
        (^P: (member Follows: ^M -> unit) (property, model))

    /// <summary>What <c>lean</c> calls, finding its form: only proptastic's own code calls it.</summary>
    [<ComponentModel.EditorBrowsable(ComponentModel.EditorBrowsableState.Never)>]
    let inline leanOf (witness: ^W) (given: ^A) =
        ((^W or ^A): (static member Of: ^A * ^W -> Model) (given, witness))

    /// <summary>
    /// A model Lean's Lake built: by its name, <c>lean "Counter"</c>, the program Lake built in
    /// models/lean; or a project at a path and its executable, <c>lean ("models/lean", "counter")</c>.
    /// </summary>
    let inline lean given =
        leanOf Unchecked.defaultof<LeanOf> given

    /// <summary>What <c>spec</c> calls, finding its form: only proptastic's own code calls it.</summary>
    [<ComponentModel.EditorBrowsable(ComponentModel.EditorBrowsableState.Never)>]
    let inline specOf (witness: ^W) (given: ^A) =
        ((^W or ^A): (static member Of: ^A * ^W -> struct (string * string)) (given, witness))

    /// <summary>
    /// A TLA+ spec a stateful test follows, <c>|> follows (spec "Counter" variables within)</c>:
    /// by its name, the graph TLC dumped in models/tla, or with none, each step judged by TLC; or
    /// a name and a graph at a path, <c>spec ("Reserve", "specs/Reserve.dot") …</c>.
    /// <paramref name="variables"/> gives the spec's variables from the state, as a record,
    /// <c>fun counter -> {| i = counter.Get() |}</c>, and <paramref name="within"/> says whether
    /// the state is within the config's constants.
    /// </summary>
    let inline spec given (variables: 'State -> 'Variables) (within: 'State -> bool) : Spec<'State> =
        let struct (name, graph) = specOf Unchecked.defaultof<SpecOf> given
        Properties.Spec(name, Func<'State, 'Variables>(variables), Func<'State, bool>(within), graph)

    /// <summary>A model in any language: an executable that speaks the model protocol, and its arguments, <c>command "python3" [ "model.py" ]</c>.</summary>
    let command (executable: string) (arguments: string list) : Model =
        Properties.Command(executable, Array.ofList arguments)

    /// <summary>The steps run on <paramref name="count"/> threads at once, sharing one state, every schedule within the bound: <c>forAll steps |> threads 2 |> check ()</c>.</summary>
    let inline threads (count: int) (property: ^P) =
        (^P: (member Threads: int -> ^T) (property, count))

    /// <summary>Inside a check: skips the try unless <paramref name="condition"/> holds.</summary>
    let assume (condition: bool) = Properties.Assume condition

    /// <summary>Inside a check: counts the try under <paramref name="label"/> when <paramref name="condition"/> holds.</summary>
    let classify (condition: bool) (label: string) = Properties.Classify(condition, label)

    /// <summary>Inside a check: fails the property unless <paramref name="condition"/> holds on at least <paramref name="percent"/> of tries.</summary>
    let require (percent: float) (condition: bool) (label: string) =
        Properties.Require(percent, condition, label)

    /// <summary>Inside a check: a score the search climbs, under <paramref name="label"/>, "" for none.</summary>
    let target (score: float) (label: string) = Properties.Target(score, label)

    /// <summary>The <c>domain { }</c> computation expression.</summary>
    let domain = DomainBuilder()

    /// <summary>Booleans: <c>false</c>, then <c>true</c>.</summary>
    let booleans () = Properties.Booleans()

    /// <summary>Whole numbers of 32 bits: <c>integers () |> Domain.atLeast 0</c>.</summary>
    let integers () = Properties.Integers()

    /// <summary>Whole numbers of another width: <c>integersOf&lt;int64&gt; ()</c>.</summary>
#if NETSTANDARD2_1
    let integersOf<'T when 'T: struct and 'T: (new: unit -> 'T) and 'T :> ValueType> () = Properties.Integers<'T>()
#else
    let integersOf<'T when 'T :> Numerics.IBinaryInteger<'T> and 'T :> Numerics.IMinMaxValue<'T>> () =
        Properties.Integers<'T>()
#endif

    /// <summary>Floats of 64 bits, F#'s <c>float</c>.</summary>
    let doubles () = Properties.Doubles()

    /// <summary>Floats of 32 bits, F#'s <c>float32</c>.</summary>
    let floats () = Properties.Floats()

    /// <summary>Decimals.</summary>
    let decimals () = Properties.Decimals()

    /// <summary>Whole numbers of any size, F#'s <c>bigint</c>.</summary>
    let bigIntegers () = Properties.BigIntegers()

    /// <summary>Strings of any characters.</summary>
    let strings () = Properties.Strings()

    /// <summary>Byte arrays.</summary>
    let bytes () = Properties.Bytes()

    /// <summary>F# lists of values from <paramref name="elements"/>.</summary>
    let lists (elements: Domain<'T>) : Domain<'T list> =
        Converted<List<'T>, 'T list>(Properties.Lists elements, fun drawn -> List.ofSeq drawn)

    /// <summary>F# sets of values from <paramref name="elements"/>.</summary>
    let sets (elements: Domain<'T>) : Domain<Set<'T>> =
        Converted<HashSet<'T>, Set<'T>>(Properties.Sets elements, fun drawn -> Set.ofSeq drawn)

    /// <summary>F# maps of keys from <paramref name="keys"/> to values from <paramref name="values"/>.</summary>
    let maps (keys: Domain<'K>) (values: Domain<'V>) : Domain<Map<'K, 'V>> =
        Converted<Dictionary<'K, 'V>, Map<'K, 'V>>(
            Properties.Maps(keys, values),
            fun drawn -> drawn |> Seq.map (fun entry -> entry.Key, entry.Value) |> Map.ofSeq
        )

    /// <summary>F# options: <c>Some</c> of a value from <paramref name="values"/>, or <c>None</c>.</summary>
    let optionals (values: Domain<'T>) : Domain<'T option> =
        Optionals<'T, 'T option>(values, Some, None)

    /// <summary>One of <paramref name="values"/>, the first the simplest.</summary>
    let elements (values: 'T list) : Domain<'T> =
        Properties.Elements(Array.ofList values)

    /// <summary>A value from one of <paramref name="domains"/>, the first the simplest.</summary>
    let oneOf (domains: Domain<'T> list) : Domain<'T> = Properties.OneOf(Array.ofList domains)

    /// <summary>A domain picked <paramref name="weight"/> times as often by <c>oneOf</c>.</summary>
    let weighted (weight: int) (domain: Domain<'T>) : Domain<'T> = Properties.Weighted(weight, domain)

    /// <summary>What <c>recursive</c> calls, finding its form: only proptastic's own code calls it.</summary>
    [<ComponentModel.EditorBrowsable(ComponentModel.EditorBrowsableState.Never)>]
    // The form is found by what comes first alone: a rule in the support would have F# settle it
    // before it reads a lambda, so `recursive leaf (fun inner -> …)` wouldn't compile.
    let inline recursiveOf (witness: ^W) (first: ^A) (rule: ^F) =
        ((^W or ^A): (static member Of: ^A * ^F * ^W -> ^D) (first, rule, witness))

    /// <summary>
    /// Values that hold others like them: <c>recursive leaf (fun inner -> …)</c>, a leaf or what
    /// holds the values <c>inner</c> draws; or <c>recursive start (fun told inner -> …)</c>, where
    /// each value is told what it may be and draws the values it holds by <c>inner</c> with what
    /// they're told.
    /// </summary>
    let inline recursive first rule =
        recursiveOf Unchecked.defaultof<RecursiveOf> first rule

    /// <summary>Values of <typeparamref name="T"/>, found from the type: records, unions, tuples, lists, options, sets and maps by F#'s forms, the rest as C#'s <c>Any</c> finds them.</summary>
    let any<'T> () : Domain<'T> = Anys.make<'T> Given.None

    /// <summary>Dates.</summary>
    let dates () = Properties.Dates()

    /// <summary>Times of day.</summary>
    let times () = Properties.Times()

    /// <summary>Dates and times.</summary>
    let dateTimes () = Properties.DateTimes()

    /// <summary>Instants, with an offset of zero.</summary>
    let instants () = Properties.Instants()

    /// <summary>Durations.</summary>
    let durations () = Properties.Durations()

    /// <summary>Offsets from UTC.</summary>
    let offsets () = Properties.Offsets()

    /// <summary>UUIDs, F#'s <c>Guid</c>.</summary>
    let uuids () = Properties.Uuids()

    /// <summary>Numbers written as text.</summary>
    let numerals () = Properties.Numerals()

    /// <summary>What <c>paths</c> calls: only proptastic's own code calls it.</summary>
    [<ComponentModel.EditorBrowsable(ComponentModel.EditorBrowsableState.Never)>]
    let inline pathsOf (witness: ^W) (given: ^A) =
        ((^W or ^A): (static member Paths: ^A * ^W -> Paths) (given, witness))

    /// <summary>Paths: <c>paths ()</c>, portable ones, or under a profile, <c>paths PathProfile.Posix</c>.</summary>
    let inline paths given =
        pathsOf Unchecked.defaultof<GivenOf> given

    /// <summary>Numbers that pass the Luhn check.</summary>
    let luhnNumbers () = Properties.LuhnNumbers()

    /// <summary>IBANs.</summary>
    let ibans () = Properties.Ibans()

    /// <summary>ISINs.</summary>
    let isins () = Properties.Isins()

    /// <summary>ISBNs.</summary>
    let isbns () = Properties.Isbns()

    /// <summary>IP addresses.</summary>
    let ipAddresses () = Internet.IpAddresses()

    /// <summary>What <c>domains</c> calls, finding its form: only proptastic's own code calls it.</summary>
    [<ComponentModel.EditorBrowsable(ComponentModel.EditorBrowsableState.Never)>]
    let inline domainsOf (witness: ^W) (given: ^A) =
        ((^W or ^A): (static member Domains: ^A * ^W -> Domain<string>) (given, witness))

    /// <summary>What <c>emails</c> calls: only proptastic's own code calls it.</summary>
    [<ComponentModel.EditorBrowsable(ComponentModel.EditorBrowsableState.Never)>]
    let inline emailsOf (witness: ^W) (given: ^A) =
        ((^W or ^A): (static member Emails: ^A * ^W -> Domain<string>) (given, witness))

    /// <summary>What <c>urls</c> calls: only proptastic's own code calls it.</summary>
    [<ComponentModel.EditorBrowsable(ComponentModel.EditorBrowsableState.Never)>]
    let inline urlsOf (witness: ^W) (given: ^A) =
        ((^W or ^A): (static member Urls: ^A * ^W -> Domain<string>) (given, witness))

    /// <summary>Domain names: <c>domains ()</c>, under common top-level domains, or under the test's own, <c>domains (elements [ "test" ])</c>.</summary>
    let inline domains given =
        domainsOf Unchecked.defaultof<GivenOf> given

    /// <summary>Email addresses: <c>emails ()</c>, or at the test's own hosts, <c>emails (elements [ "example.com" ])</c>.</summary>
    let inline emails given =
        emailsOf Unchecked.defaultof<GivenOf> given

    /// <summary>URLs: <c>urls ()</c>, or at the test's own hosts, <c>urls (domains ())</c>.</summary>
    let inline urls given =
        urlsOf Unchecked.defaultof<GivenOf> given

    /// <summary>
    /// The value <paramref name="handle"/> names in the run taking the step, as a step as a value
    /// takes a handle it holds: <c>accounts[account]</c>.
    /// </summary>
    type Handles<'T> with
        member handles.Item
            with get (handle: Handle): 'T = unbox<'T>(handles.Resolved handle)

    /// <summary>Steps to take on a state, each try on a new one from <paramref name="start"/>: then <c>Steps.each</c> or <c>Steps.step</c>.</summary>
    let steps (start: unit -> 'State) : Steps<'State> = Properties.Steps(Func<'State>(start))
