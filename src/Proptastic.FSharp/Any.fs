namespace Proptastic.FSharp

open System
open System.Collections.Generic
open System.Reflection
open Microsoft.FSharp.Reflection
open Proptastic

/// C#'s <c>Any</c> of a type F# found no form for, its values boxed.
type internal Boxing =
    static member internal Any<'T>() : Domain<obj> =
        Converted<'T, obj>(Properties.Any<'T>(), fun drawn -> box drawn)

/// The domains <c>Domain.withMember</c> gave members of a type <c>any</c> finds, by the type and the member's name.
type internal Given(members: Map<string * string, Domain<obj>>) =
    static member val None = Given Map.empty

    member _.With(owner: Type, name: string, domain: Domain<obj>) =
        Given(members.Add((owner.FullName, name), domain))

    member _.For(owner: Type, name: string) = members.TryFind((owner.FullName, name))

/// What <c>any</c> refuses of steps as values.
module internal Refusals =

    /// A field that holds a handle, refused, as nothing says which handles it holds.
    let ungiven (field: PropertyInfo) =
        $"proptastic: the field {field.Name} holds a Handle, so give it its handles: Domain.withMember <@ … @> (Domain.ofHandles accounts)"

/// Domains found from an F# type, as C#'s <c>Any</c> finds them from a C# one: records field by
/// field, unions case by case, tuples, and F#'s list, option, Set and Map; any other type C#'s
/// <c>Any</c> finds. A union that holds itself is drawn ever shallower, so every draw ends.
module internal Found =

    /// How many ways back into a type being drawn a union is drawn inside before only its cases
    /// that reach none of them are, as C#'s <c>Any</c> and every other edition count them.
    let private deepest = 4

    /// Where a draw is: the records and unions being drawn, the innermost first, and how many ways
    /// back into one of them it is inside.
    type Within =
        {
            Drawing: Type list
            Back: int
        }

        static member Top = { Drawing = []; Back = 0 }

        /// Inside <paramref name="value"/> too, one way back further where it's being drawn already.
        member within.Into(value: Type) =
            {
                Drawing = value :: within.Drawing
                Back = within.Back + (if List.contains value within.Drawing then 1 else 0)
            }

    let private generic (definition: Type) (value: Type) =
        value.IsGenericType && value.GetGenericTypeDefinition() = definition

    /// A domain of <paramref name="value"/>'s values, boxed, from C#'s <c>Any</c>, which draws them.
    let private csharp (value: Type) : Domain<obj> =
        typeof<Boxing>
            .GetMethod("Any", BindingFlags.NonPublic ||| BindingFlags.Static)
            .MakeGenericMethod(value)
            .Invoke(null, [||])
        :?> Domain<obj>

    /// A value made of <paramref name="parts"/>, each drawn in a field's span inside a record's, as
    /// C#'s <c>Domain(a, b, make)</c> draws its parts.
    let record (parts: Domain<obj> list) (make: obj array -> obj) : Domain<obj> =
        Properties.Domain<obj>(fun source ->
            let span = source.Open(Label.Record)

            let values =
                parts |> List.map (fun part -> source.Draw(part, Label.Field)) |> Array.ofList

            source.Close(span)
            make values)

    /// Whether <paramref name="value"/> is one of <paramref name="drawing"/>, or holds one in what
    /// it holds, its unions' cases among them.
    let rec internal reaches (drawing: Type list) (seen: HashSet<Type>) (value: Type) =
        let parts =
            if not (seen.Add value) then
                [||]
            elif value.IsArray then
                [| value.GetElementType() |]
            elif value.IsGenericType then
                value.GetGenericArguments()
            elif FSharpType.IsRecord(value, true) then
                FSharpType.GetRecordFields(value, true) |> Array.map _.PropertyType
            elif FSharpType.IsUnion(value, true) then
                FSharpType.GetUnionCases(value, true)
                |> Array.collect (fun case -> case.GetFields() |> Array.map _.PropertyType)
            else
                [||]

        List.contains value drawing || parts |> Array.exists (reaches drawing seen)

    /// <summary>
    /// A field that holds a handle, refused, as nothing says which handles it holds: a field of
    /// steps as values is given its handles, <c>Domain.ofHandles accounts</c>.
    /// </summary>
    let private handles (field: PropertyInfo) : Domain<obj> option =
        if field.PropertyType = typeof<KeptHandle> then
            Some(Properties.Domain<obj>(fun _ -> invalidOp (Refusals.ungiven field)))
        else
            None

    /// The first field of <paramref name="value"/>'s cases, or of it, a record, that holds a
    /// handle and isn't given its handles: so <c>any</c>'s steps as values can be refused as
    /// they're built.
    let ungiven (given: Given) (value: Type) : PropertyInfo option =
        let fields =
            if FSharpType.IsUnion(value, true) then
                FSharpType.GetUnionCases(value, true) |> Array.collect _.GetFields()
            elif FSharpType.IsRecord(value, true) then
                FSharpType.GetRecordFields(value, true)
            else
                [||]

        fields
        |> Array.tryFind (fun field ->
            field.PropertyType = typeof<KeptHandle>
            && (given.For(field.DeclaringType, field.Name)).IsNone)

    /// Whether <paramref name="value"/> reaches a type being drawn, so drawing it could go on for ever.
    let private reachesBack (within: Within) (value: Type) =
        reaches within.Drawing (HashSet()) value

    // Over rule 16's 25 lines when the limit came: recorded, to split.
    // fsharplint:disable-next-line MaxLinesInFunction
    let rec domainOf (given: Given) (value: Type) (within: Within) : Domain<obj> =
        if generic typedefof<list<obj>> value then
            let element = value.GetGenericArguments()[0]
            let lists = elements given element within
            let cons = value.GetMethod("Cons")
            let empty = value.GetProperty("Empty").GetValue(null)

            Converted<List<obj>, obj>(
                lists,
                fun drawn -> Seq.foldBack (fun item rest -> cons.Invoke(null, [| item; rest |])) drawn empty
            )
        elif generic typedefof<option<obj>> value then
            let held = value.GetGenericArguments()[0]
            let some = value.GetMethod("Some")

            // past Deepest ways back, an option of what reaches a type being drawn is None, from
            // no choice, so a record that holds itself twice ends, as Rust's and Swift's do
            if within.Back >= Deepest && reachesBack within held then
                Properties.Domain<obj>(fun _ -> null)
            else
                Optionals<obj, obj>(domainOf given held within, (fun drawn -> some.Invoke(null, [| drawn |])), null)
        elif value.IsArray && value.GetArrayRank() = 1 then
            let element = value.GetElementType()
            let lists = elements given element within

            Converted<List<obj>, obj>(
                lists,
                fun drawn ->
                    let made = Array.CreateInstance(element, drawn.Count)
                    drawn |> Seq.iteri (fun place item -> made.SetValue(item, place))
                    box made
            )
        elif FSharpType.IsRecord(value, true) then
            let fields = FSharpType.GetRecordFields(value, true)
            let make = FSharpValue.PreComputeRecordConstructor(value, true)
            let inside = within.Into value

            record
                [
                    for field in fields ->
                        given.For(value, field.Name)
                        |> Option.orElse (handles field)
                        |> Option.defaultWith (fun () -> domainOf given field.PropertyType inside)
                ]
                make
        elif FSharpType.IsTuple value then
            let make = FSharpValue.PreComputeTupleConstructor value

            record
                [
                    for element in FSharpType.GetTupleElements value -> domainOf given element within
                ]
                make
        elif FSharpType.IsUnion(value, true) then
            union given value (within.Into value)
        else
            csharp value

    /// A union's values: each case, its fields drawn as a record's, picked as <c>oneOf</c> picks;
    /// past <c>deepest</c> ways back, only the cases that reach no type being drawn.
    and private union (given: Given) (value: Type) (within: Within) : Domain<obj> =
        let cases = FSharpType.GetUnionCases(value, true)

        let reachesBack (case: UnionCaseInfo) =
            case.GetFields()
            |> Array.exists (fun field -> reaches within.Drawing (HashSet()) field.PropertyType)

        let kept =
            if within.Back >= deepest && cases |> Array.exists (reachesBack >> not) then
                cases |> Array.filter (reachesBack >> not)
            else
                cases

        let drawn (case: UnionCaseInfo) =
            let make = FSharpValue.PreComputeUnionConstructor(case, true)

            match case.GetFields() with
            | [||] -> Properties.Domain<obj>(fun _ -> make [||])
            | fields ->
                record
                    [
                        for field in fields ->
                            given.For(field.DeclaringType, field.Name)
                            |> Option.orElse (handles field)
                            |> Option.defaultWith (fun () -> lazyOf given field.PropertyType within)
                    ]
                    make

        Properties.OneOf(kept |> Array.map drawn)

    /// <summary>
    /// Lists of <paramref name="element"/>: where it reaches a type being drawn, found only when
    /// drawn and a quarter as many on average each way back, so a record that holds a list of
    /// itself ends, as C#'s, Rust's and Swift's do.
    /// </summary>
    and private elements (given: Given) (element: Type) (within: Within) : Lists<obj> =
        if reachesBack within element then
            let level = min within.Back (Deepest - 1)

            let average =
                Sizing.MoreChance / (1.0 - Sizing.MoreChance) / float (1 <<< (2 * level))

            Properties.Lists(lazyOf given element within).AverageSize average
        else
            Properties.Lists(domainOf given element within)

    /// A domain drawn only when it's drawn, so a union that holds itself is found once at each depth.
    and private lazyOf (given: Given) (value: Type) (within: Within) : Domain<obj> =
        let found = lazy (domainOf given value within)
        Properties.Domain<obj>(fun source -> source.Draw(found.Value))

/// The domains <c>any</c> made, each with what <c>Domain.withMember</c> gave it, so another
/// member given a domain makes it again with both.
module internal Anys =
    let private made = Runtime.CompilerServices.ConditionalWeakTable<obj, Given>()

    /// Values of <typeparamref name="T"/>, found from the type, the members <paramref name="given"/> says drawn from theirs.
    let make<'T> (given: Given) : Domain<'T> =
        let domain =
            Converted<obj, 'T>(Found.domainOf given typeof<'T> Found.Within.Top, (fun drawn -> unbox<'T> drawn))
            :> Domain<'T>

        made.Add(domain, given)
        domain

    /// What <paramref name="domain"/> was given, where <c>any</c> made it.
    let given (domain: obj) =
        match made.TryGetValue domain with
        | true, given -> Some given
        | _ -> None
