namespace Proptastic.FSharp

open System
open System.Collections
open System.Collections.Generic
open System.Globalization
open System.Reflection
open System.Runtime.InteropServices
open System.Text
open System.Text.RegularExpressions
open Microsoft.FSharp.Reflection
open Proptastic
open Proptastic.Report

/// <summary>
/// F#'s dialect for a run whose draws are of the types <paramref name="draws"/>; where
/// <paramref name="union"/>, its steps could be a union's cases, <c>Steps.each</c>'s: any
/// run's but a word's said outside one.
/// </summary>
type internal FSharpDialect(draws: Type list, union: bool) =
    inherit Dialect()


    static let fsharpNull (held: Type) =
        not (isNull held)
        && ((held.IsGenericType && held.GetGenericTypeDefinition() = typedefof<option<obj>>)
            || held = typeof<unit>)

    /// Where F#'s typed pins come from: steps as a union's cases, pinned as those cases, handles
    /// and all, where the steps could be one: in a run.
    override _.TypedPins(_: bool) =
        if union then
            "typed pins come from steps as a union, Steps.each"
        else
            ""

    override _.Hint(message: string) = Hints.spoken message

    /// A step that kept one handle as F# declares it: <c>let account1 = open()</c>.
    override _.Keeps(handle: string) = $"let {handle} = "

    new(draws: Type list) = FSharpDialect(draws, true)

    /// <summary>F#'s dialect where no draws are known: for what a word refuses as it's said.</summary>
    static member Words = FSharpDialect([], false)

    override _.Plain(value: obj, tla: bool, [<Out>] plain: byref<obj>) =
        match Plain.of' value tla with
        | Some converted ->
            plain <- converted
            true
        | None -> false

    /// A union's case, a step <c>Steps.each</c> drew, as a spec names it: the case's name its
    /// action, and its fields its arguments. An option, a list or a result names none.
    override _.Action(value: obj) =
        if isNull value then
            Nullable()
        else
            let kind = value.GetType()

            let generic =
                if kind.IsGenericType then
                    kind.GetGenericTypeDefinition()
                else
                    null

            let own =
                List.contains
                    generic
                    [
                        typedefof<option<obj>>
                        typedefof<voption<obj>>
                        typedefof<list<obj>>
                        typedefof<Result<obj, obj>>
                    ]

            if not own && Reflected.isUnion kind then
                let case, fields = Reflected.unionFields value kind
                Nullable(struct (case.Name, (fields :> IReadOnlyList<obj>)))
            else
                Nullable()

    /// The union's case a step pinned by name names, <c>Step("Deposit", Handle("account", 1), 1L)</c>,
    /// holding the step's arguments as its fields; none where the case or its fields don't match.
    override _.Case(kind: Type, name: string, arguments: IReadOnlyList<obj>) =
        let case =
            if FSharpType.IsUnion(kind, true) then
                FSharpType.GetUnionCases(kind, true)
                |> Array.tryFind (fun case -> case.Name = name)
            else
                None

        let fits (case: UnionCaseInfo) =
            let fields = case.GetFields()

            fields.Length = arguments.Count
            && Seq.forall2
                (fun (field: PropertyInfo) (argument: obj) ->
                    isNull argument || field.PropertyType.IsInstanceOfType argument)
                fields
                arguments

        match case with
        | Some case when fits case -> FSharpValue.MakeUnion(case, Array.ofSeq arguments, true)
        | _ -> null

    override _.Of(value: obj) =
        match Forms.spoken Shown.Of value false with
        | Spoken spelled -> spelled
        | _ -> null

    override _.Null() =
        match draws |> List.filter fsharpNull |> List.distinct with
        | [ held ] when draws |> List.forall (fun draw -> draw = held || draw.IsValueType) ->
            if held = typeof<unit> then Text "()" else Text "None"
        | _ -> null

    override _.Writes(value: obj, [<Out>] written: byref<Spelled>) =
        match Forms.spoken Shown.Written value true with
        | Spoken spelled ->
            written <- spelled
            true
        | NoLiteral ->
            written <- null
            true
        | NotMine -> false

    /// Building values that meet a filter, as F# combines two domains.
    override _.Combining =
        "forAll (domain {\n    let! a = integers ()\n    and! b = integers ()\n    return (min a b, max a b) })"

    /// A C# record as F# makes one: its constructor's arguments, then each member it sets by
    /// name, <c>new Loaded("a", Level = 1)</c>, as F# sets a <c>required</c> or <c>init</c> member.
    override _.Made(kind, arguments, initialized) =
        Items($"new {kind}(", [ yield! arguments; for field in initialized -> field :> Spelled ], ")")

    override _.Pin(values, names) =
        match List.ofSeq values with
        | [ only ] -> Forms.applied "|> example" only
        | many ->
            let named =
                many
                |> List.mapi (fun place value ->
                    match names[place] with
                    | null -> value
                    | name -> Field($"(* {name} *) ", value) :> Spelled)

            Field("|> example ", Forms.commas "(" named ")")

    override _.SeedPin(seed) =
        let hex = seed.Value.ToString("x", CultureInfo.InvariantCulture)
        $"|> seed 0x{hex}UL  // no source form for this input"

    override _.Steps(steps) =
        Field("|> example ", Forms.semis "[" (List.ofSeq steps) "]")

    override _.Step(name, arguments) =
        let named = Text(Escaping.Quoted name) :> Spelled
        Forms.commas "Step(" (named :: List.ofSeq arguments) ")"

    /// Steps on threads as F# pins them: <c>|> example [ Steps.first [ … ]; Steps.thread [ … ] ]</c>.
    override _.Parts(first, threads) =
        let part (word: string) (steps: Spelled seq) =
            Forms.applied word (Forms.semis "[" (List.ofSeq steps) "]")

        let parts =
            [
                if first.Count > 0 then
                    yield part "Steps.first" first
                for steps in threads do
                    yield part "Steps.thread" steps
            ]

        Field("|> example ", Forms.semis "[" parts "]")

/// Words said outside a run, in F#'s dialect, so what they refuse names F#'s words.
module internal Said =

    /// What <paramref name="word"/> gives, said in F#: its refusal in F#'s words.
    let inFSharp (word: unit -> 'T) =
        use _ = Dialect.Spoken FSharpDialect.Words
        word ()
