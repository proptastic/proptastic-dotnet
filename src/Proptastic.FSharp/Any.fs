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

/// Domains found from an F# type, as C#'s <c>Any</c> finds them from a C# one: records field by
/// field, unions case by case, tuples, and F#'s list, option, Set and Map; any other type C#'s
/// <c>Any</c> finds. A union that holds itself is drawn ever shallower, so every draw ends.
module internal Found =

    /// How deep a union that holds itself is drawn before only its cases that don't are.
    let private Deepest = 4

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

    /// Whether <paramref name="value"/> holds <paramref name="union"/>, itself or in what it holds.
    let rec private holds (union: Type) (seen: HashSet<Type>) (value: Type) =
        value = union
        || (seen.Add value
            && value.IsGenericType
            && value.GetGenericArguments() |> Array.exists (holds union seen))
        || (FSharpType.IsRecord(value, true)
            && FSharpType.GetRecordFields(value, true)
               |> Array.exists (fun field -> seen.Add field.PropertyType && holds union seen field.PropertyType))
        || (FSharpType.IsTuple value
            && FSharpType.GetTupleElements value |> Array.exists (holds union seen))

    let rec domainOf (given: Given) (value: Type) (depth: int) : Domain<obj> =
        if generic typedefof<list<obj>> value then
            let element = value.GetGenericArguments()[0]
            let lists = Properties.Lists(domainOf given element depth)
            let cons = value.GetMethod("Cons")
            let empty = value.GetProperty("Empty").GetValue(null)

            Converted<List<obj>, obj>(
                lists,
                fun drawn -> Seq.foldBack (fun item rest -> cons.Invoke(null, [| item; rest |])) drawn empty
            )
        elif generic typedefof<option<obj>> value then
            let held = value.GetGenericArguments()[0]
            let some = value.GetMethod("Some")
            Optionals<obj, obj>(domainOf given held depth, (fun drawn -> some.Invoke(null, [| drawn |])), null)
        elif value.IsArray && value.GetArrayRank() = 1 then
            let element = value.GetElementType()
            let lists = Properties.Lists(domainOf given element depth)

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

            record
                [
                    for field in fields ->
                        given.For(value, field.Name)
                        |> Option.defaultWith (fun () -> domainOf given field.PropertyType depth)
                ]
                make
        elif FSharpType.IsTuple value then
            let make = FSharpValue.PreComputeTupleConstructor value

            record
                [
                    for element in FSharpType.GetTupleElements value -> domainOf given element depth
                ]
                make
        elif FSharpType.IsUnion(value, true) then
            union given value depth
        else
            csharp value

    /// A union's values: each case, its fields drawn as a record's, picked as <c>oneOf</c> picks;
    /// past <see cref="Deepest"/>, only the cases that don't hold the union.
    and private union (given: Given) (value: Type) (depth: int) : Domain<obj> =
        let cases = FSharpType.GetUnionCases(value, true)

        let recursive (case: UnionCaseInfo) =
            case.GetFields()
            |> Array.exists (fun field -> holds value (HashSet()) field.PropertyType)

        let kept =
            if depth >= Deepest && cases |> Array.exists (recursive >> not) then
                cases |> Array.filter (recursive >> not)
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
                            given.For(case.DeclaringType, field.Name)
                            |> Option.defaultWith (fun () -> lazyOf given field.PropertyType (depth + 1))
                    ]
                    make

        Properties.OneOf(kept |> Array.map drawn)

    /// A domain drawn only when it's drawn, so a union that holds itself is found once at each depth.
    and private lazyOf (given: Given) (value: Type) (depth: int) : Domain<obj> =
        let found = lazy (domainOf given value depth)
        Properties.Domain<obj>(fun source -> source.Draw(found.Value))

/// The domains <c>any</c> made, each with what <c>Domain.withMember</c> gave it, so another
/// member given a domain makes it again with both.
module internal Anys =
    let private made = Runtime.CompilerServices.ConditionalWeakTable<obj, Given>()

    /// Values of <typeparamref name="T"/>, found from the type, the members <paramref name="given"/> says drawn from theirs.
    let make<'T> (given: Given) : Domain<'T> =
        let domain =
            Converted<obj, 'T>(Found.domainOf given typeof<'T> 0, (fun drawn -> unbox<'T> drawn)) :> Domain<'T>

        made.Add(domain, given)
        domain

    /// What <paramref name="domain"/> was given, where <c>any</c> made it.
    let given (domain: obj) =
        match made.TryGetValue domain with
        | true, given -> Some given
        | _ -> None
