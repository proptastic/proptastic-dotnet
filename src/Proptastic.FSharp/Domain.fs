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

/// <summary>The handles a step as a value holds, so it's skipped while one isn't live, as a step by name is.</summary>
module internal Kept =

    /// Whether values of <paramref name="value"/> can hold a handle.
    let holds (value: Type) =
        Found.reaches [ typeof<KeptHandle> ] (HashSet()) value

    /// The handles <paramref name="value"/> holds, in its fields and what they hold.
    let rec private within (value: obj) : KeptHandle seq =
        match value with
        | null -> Seq.empty
        | :? KeptHandle as handle -> Seq.singleton handle
        | _ ->
            let kind = value.GetType()

            if FSharpType.IsUnion(kind, true) then
                snd (FSharpValue.GetUnionFields(value, kind, true)) |> Seq.collect within
            elif FSharpType.IsRecord(kind, true) then
                FSharpValue.GetRecordFields(value, true) |> Seq.collect within
            elif FSharpType.IsTuple kind then
                FSharpValue.GetTupleFields value |> Seq.collect within
            else
                Seq.empty

    /// Skips the step being taken where <paramref name="step"/> holds a handle that isn't live in its run.
    let live (step: obj) =
        let pool = Stateful.Pool.Current

        if
            within step
            |> Seq.exists (fun handle -> isNull pool || isNull (pool.Value handle))
        then
            raise (Stateful.NotLive())

/// <summary>The member a quotation <c>Domain.withMember</c> takes names.</summary>
module internal Picked =

    /// The member <paramref name="body"/> reads of <paramref name="value"/>, the lambda's
    /// parameter: a record's field, <c>trade.Quantity</c>, or a union case's, matched,
    /// <c>fun (Move (quantity = quantity)) -> quantity</c> or <c>function Expire order -> order | _ -> ""</c>.
    let rec from (value: Var) (body: Expr) : PropertyInfo option =
        match body with
        | Patterns.PropertyGet(Some(Patterns.Var read), picked, []) when read = value -> Some picked
        | Patterns.Let(bound, Patterns.PropertyGet(Some(Patterns.Var read), picked, []), Patterns.Var result) when
            read = value && result = bound
            ->
            Some picked
        | Patterns.IfThenElse(Patterns.UnionCaseTest(Patterns.Var read, _), matched, _) when read = value ->
            from value matched
        | _ -> None

/// <summary>
/// What refines or combines a domain, qualified as F# qualifies <c>List.map</c>:
/// <c>integers () |> Domain.atLeast 0</c>. <c>open Proptastic.FSharp.Domain</c> brings them bare.
/// </summary>
[<CompilationRepresentation(CompilationRepresentationFlags.ModuleSuffix)>]
module Domain =

    /// <summary>
    /// A handle the run kept and hasn't dropped, drawn as a step's argument draws one, for a step
    /// as a value to hold: <c>domain { let! account = Domain.ofHandles accounts … }</c>. Its step
    /// takes the value it names, <c>accounts[account]</c>, and is skipped while it isn't live.
    /// </summary>
    let ofHandles (handles: Handles<'T>) : Domain<Handle> = handles.Drawing()

    /// <summary>The domain's values, each made into another by <paramref name="transform"/>.</summary>
    let map (transform: 'T -> 'U) (domain: Domain<'T>) : Domain<'U> = domain.Map(Func<'T, 'U>(transform))

    /// <summary>The domain's values that <paramref name="keep"/> holds of.</summary>
    let filter (keep: 'T -> bool) (domain: Domain<'T>) : Domain<'T> = domain.Filter(Func<'T, bool>(keep))

    /// <summary>A value from the domain <paramref name="pick"/> makes of one of this domain's.</summary>
    let flatMap (pick: 'T -> Domain<'U>) (domain: Domain<'T>) : Domain<'U> =
        domain.FlatMap(Func<'T, Domain<'U>>(pick))

    /// <summary>A domain drawn by <paramref name="body"/> from a source: the function form of <c>domain { }</c>.</summary>
    let ofSource (body: Source -> 'T) : Domain<'T> =
        Properties.Domain<'T>(Func<Source, 'T>(body))

    /// <summary>What <c>Domain.excluding</c> calls, finding its form: only proptastic's own code calls it.</summary>
    [<ComponentModel.EditorBrowsable(ComponentModel.EditorBrowsableState.Never)>]
    let inline excludingOf (witness: ^W) (left: ^V) (domain: ^D) =
        ((^W or ^D): (static member Of: ^V * ^D * ^W -> ^R) (left, domain, witness))

    /// <summary>
    /// The domain without <paramref name="left"/>: values, <c>Domain.excluding [ 0 ]</c>, integers
    /// and dates staying what they were; or, of dates, days of the week,
    /// <c>Domain.excluding [ DayOfWeek.Sunday ]</c>, or what leaves a date out,
    /// <c>Domain.excluding (fun day -> day.Day = 13)</c>.
    /// </summary>
    let inline excluding left domain =
        excludingOf Unchecked.defaultof<ExcludingOf> left domain

    /// <summary>The domain, <paramref name="values"/> drawn more often, as its edges.</summary>
    let edges (values: 'T list) (domain: Domain<'T>) : Domain<'T> = domain.Edges(Array.ofList values)

    /// <summary>The domain, its values written in a pin as <paramref name="form"/> writes them.</summary>
    let writtenAs (form: 'T -> string) (domain: Domain<'T>) : Domain<'T> =
        domain.WrittenAs(Func<'T, string>(form))

    /// <summary>The domain, named <paramref name="label"/> where a check's parameter can't name it.</summary>
    let named (label: string) (domain: Domain<'T>) : Domain<'T> = domain.Named label

    /// <summary>Values at least <paramref name="bound"/>.</summary>
    let inline atLeast (bound: ^B) (domain: ^D) : ^D =
        (^D: (member AtLeast: ^B -> ^D) (domain, bound))

    /// <summary>Values at most <paramref name="bound"/>.</summary>
    let inline atMost (bound: ^B) (domain: ^D) : ^D =
        (^D: (member AtMost: ^B -> ^D) (domain, bound))

    /// <summary>Values greater than <paramref name="bound"/>.</summary>
    let inline greaterThan (bound: ^B) (domain: ^D) : ^D =
        (^D: (member GreaterThan: ^B -> ^D) (domain, bound))

    /// <summary>Values less than <paramref name="bound"/>.</summary>
    let inline lessThan (bound: ^B) (domain: ^D) : ^D =
        (^D: (member LessThan: ^B -> ^D) (domain, bound))

    /// <summary>Finite floats: no NaN or infinity.</summary>
    let inline finite (domain: ^D) : ^D =
        (^D: (member Finite: unit -> ^D) domain)

    /// <summary>Decimals with at most <paramref name="most"/> places.</summary>
    let places (most: int) (domain: Decimals) = domain.Places most

    /// <summary>Dates on the days of the week given.</summary>
    let on (weekdays: DayOfWeek list) (domain: Dates) = domain.On(Array.ofList weekdays)

    /// <summary>Times a whole number of <paramref name="step"/>s apart.</summary>
    let inline every (step: TimeSpan) (domain: ^D) : ^D =
        (^D: (member Every: TimeSpan -> ^D) (domain, step))

    /// <summary>Strings of characters from <paramref name="alphabets"/>.</summary>
    let from (alphabets: string list) (domain: Strings) = domain.From(Array.ofList alphabets)

    /// <summary>Strings that match <paramref name="regex"/>.</summary>
    let matching (regex: string) (domain: Strings) =
        Said.inFSharp (fun () -> domain.Matching regex)

    /// <summary>Strings with a character other than white space.</summary>
    let nonBlank (domain: Strings) = domain.NonBlank()

    /// <summary>Strings with no line break.</summary>
    let singleLine (domain: Strings) = domain.SingleLine()

    /// <summary>Strings that may hold half a surrogate pair alone.</summary>
    let loneSurrogates (domain: Strings) = domain.LoneSurrogates()

    /// <summary>Strings of about <paramref name="average"/> characters.</summary>
    let averageLength (average: float) (domain: Strings) = domain.AverageLength average

    /// <summary>The bytes as base64 text, standard and padded unless refined: <c>bytes () |> Domain.inBase64</c>.</summary>
    let inBase64 (domain: Bytes) = domain.InBase64()

    /// <summary>Base64 text in the URL-safe alphabet.</summary>
    let urlSafe (domain: InBase64) = domain.UrlSafe()

    /// <summary>Base64 text without its padding.</summary>
    let unpadded (domain: InBase64) = domain.Unpadded()

    /// <summary>The bytes as hex text: <c>bytes () |> Domain.inHex</c>.</summary>
    let inHex (domain: Bytes) = domain.InHex()

    /// <summary>Encoded text a strict decoder must refuse: <c>bytes () |> Domain.inHex |> Domain.nonCanonical</c>.</summary>
    let inline nonCanonical (domain: ^D) : Domain<string> =
        (^D: (member NonCanonical: unit -> Domain<string>) domain)

    /// <summary>Dates or date-times as a spreadsheet's serial numbers: <c>dates () |> Domain.inSerials Serial.Excel1900</c>.</summary>
    let inline inSerials (system: Serial) (domain: ^D) : Domain<float> =
        (^D: (member InSerials: Serial -> Domain<float>) (domain, system))

    /// <summary>Identifiers with one character mistyped, which the check must refuse.</summary>
    let mistyped (domain: Identifiers) = domain.Mistyped()

    /// <summary>What a sized domain's refinement word is called with: a count, one bound, or two.</summary>
    type private Sizes =
        {
            Word: string
            Types: Type array
            Arguments: obj array
        }

    let private sizes (word: string) (size: obj) =
        match size with
        | :? int as count ->
            {
                Word = word
                Types = [| typeof<int> |]
                Arguments = [| count |]
            }
        | :? Size as bound ->
            {
                Word = word
                Types = [| typeof<Bound> |]
                Arguments = [| bound.Bound |]
            }
        | :? (Size * Size) as (first, second) ->
            {
                Word = word
                Types = [| typeof<Bound>; typeof<Bound> |]
                Arguments = [| first.Bound; second.Bound |]
            }
        | _ -> invalidArg "size" $"proptastic: Domain.{word} takes a count, a Size, or two: {size}"

    /// <summary>
    /// <paramref name="domain"/> refined by its word <paramref name="said"/>, called on it, or on
    /// the C# domain an F# one converts: a list's <c>Lists</c>, a string's <c>Strings</c>.
    /// </summary>
    let private refined (said: Sizes) (domain: obj) : obj =
        let call (target: obj) =
            match
                target
                    .GetType()
                    .GetMethod(said.Word.Substring(0, 1).ToUpperInvariant() + said.Word.Substring 1, said.Types)
            with
            | null ->
                invalidArg
                    "domain"
                    $"proptastic: Domain.{said.Word} refines lists, sets, maps, strings and bytes, not {target.GetType().Name}"
            | refine -> refine.Invoke(target, said.Arguments)

        let kind = domain.GetType()

        if
            kind.IsGenericType
            && kind.GetGenericTypeDefinition() = typedefof<Converted<obj, obj>>
        then
            let flags = BindingFlags.NonPublic ||| BindingFlags.Instance
            let inner = kind.GetProperty("Inner", flags).GetValue domain
            let convert = kind.GetProperty("Convert", flags).GetValue domain

            Activator.CreateInstance(kind, flags ||| BindingFlags.Public, null, [| call inner; convert |], null)
        else
            call domain

    /// <summary>Collections of a size: <c>Domain.ofSize 5</c>, <c>Domain.ofSize (AtMost 10)</c>, <c>Domain.ofSize (AtLeast 1, AtMost 50)</c>.</summary>
    let ofSize (size: 'Size) (domain: 'D :> Domain<'T>) : 'D =
        refined (sizes "ofSize" (box size)) domain :?> 'D

    /// <summary>Strings of a length: <c>Domain.ofLength 5</c>, <c>Domain.ofLength (AtLeast 1)</c>, <c>Domain.ofLength (AtLeast 1, AtMost 50)</c>.</summary>
    let ofLength (length: 'Size) (domain: 'D :> Domain<'T>) : 'D =
        refined (sizes "ofLength" (box length)) domain :?> 'D

    /// <summary>Collections or strings with something in them.</summary>
    let nonEmpty (domain: 'D :> Domain<'T>) : 'D =
        refined
            {
                Word = "nonEmpty"
                Types = [||]
                Arguments = [||]
            }
            domain
        :?> 'D

    /// <summary>Collections of about <paramref name="average"/> elements.</summary>
    let averageSize (average: float) (domain: 'D :> Domain<'T>) : 'D =
        refined
            {
                Word = "averageSize"
                Types = [| typeof<float> |]
                Arguments = [| average |]
            }
            domain
        :?> 'D

    /// <summary>
    /// An <c>any</c> with one member, a record's field or a union case's, given a domain of its
    /// own: <c>any&lt;Trade&gt; () |> Domain.withMember &lt;@ fun trade -> trade.Quantity @&gt; (integers () |> Domain.atLeast 1)</c>.
    /// A union case's field is named by matching it: <c>&lt;@ fun (Move (quantity = quantity)) -> quantity @&gt;</c>,
    /// or, of a union of several cases, <c>&lt;@ function Deposit (amount = amount) -> amount | _ -> 0L @&gt;</c>.
    /// The vocabulary's <c>with</c>, a keyword in F#.
    /// </summary>
    let withMember (pick: Expr<'T -> 'Member>) (values: Domain<'Member>) (any: Domain<'T>) : Domain<'T> =
        let picked =
            match pick with
            | Patterns.Lambda(value, body) -> Picked.from value body
            | _ -> None

        let owner, name =
            match picked with
            | Some picked -> picked.DeclaringType, picked.Name
            | None ->
                invalidArg
                    "pick"
                    $"proptastic: Domain.withMember names a member, <@ fun value -> value.Member @>: {pick}"

        match Anys.given any, box any with
        | Some given, _ ->
            Anys.make<'T>(given.With(owner, name, Converted<'Member, obj>(values, (fun drawn -> box drawn))))
        | None, (:? Any<'T> as csharp) ->
            let expression =
                LeafExpressionConverter.QuotationToLambdaExpression(<@ Func<'T, 'Member>(%pick) @>)

            csharp.With<'Member>(expression, values)
        | None, _ -> invalidArg "any" "proptastic: Domain.withMember gives a member of an any<…> () a domain"
