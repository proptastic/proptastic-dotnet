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

/// F#'s dialect: how a failure prints a value and a pin writes it, so the pin pastes into the
/// pipe it came from, <c>|> example [0; 0]</c>. Made for a run with the types of its draws, so a
/// draw that's <c>None</c>, null at run time, reads as one.
/// F#'s values as the C# values a model's JSON and a spec's state are written from: an option
/// as what it holds, a union's case as a C# variant, named as <c>[&lt;JsonPropertyName&gt;]</c>
/// names it, a map as a dictionary and a set as a set.
module internal Plain =

    let private isOf (generic: Type) (kind: Type) =
        kind.IsGenericType && kind.GetGenericTypeDefinition() = generic

    /// The name System.Text.Json's <c>[&lt;JsonPropertyName&gt;]</c> gives what
    /// <paramref name="attributes"/> mark, found by its name, as C#'s are, so a project without
    /// System.Text.Json has none.
    let private renamed (attributes: obj seq) =
        attributes
        |> Seq.tryPick (fun attribute ->
            let kind = attribute.GetType()

            if kind.FullName = "System.Text.Json.Serialization.JsonPropertyNameAttribute" then
                Some(kind.GetProperty("Name").GetValue attribute :?> string)
            else
                None)

    /// A field's name as a model's JSON names it, as C#'s properties are: as
    /// <c>[&lt;JsonPropertyName&gt;]</c> names it, else in camel case.
    let private camel (field: PropertyInfo) =
        match renamed (field.GetCustomAttributes true) with
        | Some name -> name
        | None ->
            let name = field.Name
            string (Char.ToLowerInvariant name[0]) + name.Substring 1

    let private entries (value: obj) =
        let pairs = Dictionary<obj, obj>()

        for entry in value :?> IEnumerable do
            let kind = entry.GetType()
            pairs[kind.GetProperty("Key").GetValue entry] <- kind.GetProperty("Value").GetValue entry

        pairs

    /// A union's case: a case with no fields its name, and one with fields those fields, tagged
    /// with its name unless it's a spec's state, as C#'s variants are written.
    let private case (value: obj) (kind: Type) (tla: bool) : obj =
        let case, values = Reflected.unionFields value kind
        let fields = Dictionary<obj, obj>()

        for field, held in Array.zip (case.GetFields()) values do
            fields[camel field] <- held

        let name = renamed (case.GetCustomAttributes()) |> Option.defaultValue case.Name

        match fields.Count, tla with
        | 0, _ -> box name
        | _, true -> box fields
        | _, false -> box (Dictionary<obj, obj>(dict [ box name, box fields ]))

    /// <paramref name="value"/> as C# writes it, where it's F#'s own; none where it isn't.
    let of' (value: obj) (tla: bool) : obj option =
        let kind = value.GetType()

        if isOf typedefof<option<obj>> kind || isOf typedefof<voption<obj>> kind then
            let case, values = Reflected.unionFields value kind

            Some(
                if case.Tag = 0 && values.Length = 0 then
                    null
                else
                    values[0]
            )
        elif isOf typedefof<Map<int, obj>> kind then
            Some(box (entries value))
        elif isOf typedefof<Set<int>> kind then
            Some(box (HashSet<obj>(Seq.cast<obj>(value :?> IEnumerable))))
        elif isOf typedefof<list<obj>> kind then
            None
        elif Reflected.isUnion kind then
            Some(case value kind tla)
        else
            None
