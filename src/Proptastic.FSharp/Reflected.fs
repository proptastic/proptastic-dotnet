namespace Proptastic.FSharp

open System
open System.Collections.Concurrent
open Microsoft.FSharp.Reflection

/// <summary>
/// What F#'s reflection says of a type, found once for each type: a union's case and fields,
/// whether a type is a union or a record, and whether its cases need its name. F# asks each again
/// for every value, so a step a union's case drew, spelled as a failure would show it, cost more
/// to draw than the rest of the try.
/// </summary>
module internal Reflected =

    /// A union's cases, each with what reads its fields, and what reads which case a value is.
    type private Cases =
        {
            Tag: obj -> int
            Each: (UnionCaseInfo * (obj -> obj array)) array
        }

    let private unions = ConcurrentDictionary<Type, bool>()

    let private records = ConcurrentDictionary<Type, bool>()

    let private cases = ConcurrentDictionary<Type, Cases>()

    let private qualifiedOnes = ConcurrentDictionary<Type, bool>()

    let private fieldTypes = ConcurrentDictionary<Type * int, Type array>()

    /// Whether <paramref name="kind"/> is a union, its private ones too.
    let isUnion (kind: Type) =
        unions.GetOrAdd(kind, fun kind -> FSharpType.IsUnion(kind, true))

    /// Whether <paramref name="kind"/> is a record, its private ones too.
    let isRecord (kind: Type) =
        records.GetOrAdd(kind, fun kind -> FSharpType.IsRecord(kind, true))

    let private casesOf (kind: Type) =
        cases.GetOrAdd(
            kind,
            fun kind ->
                {
                    Tag = FSharpValue.PreComputeUnionTagReader(kind, true)
                    Each =
                        FSharpType.GetUnionCases(kind, true)
                        |> Array.map (fun case -> case, FSharpValue.PreComputeUnionReader(case, true))
                }
        )

    /// The case <paramref name="value"/>, of the union <paramref name="kind"/>, is, and its fields.
    let unionFields (value: obj) (kind: Type) =
        let union = casesOf kind
        let case, read = union.Each[union.Tag value]
        case, read value

    /// Whether a union's case needs its type's name: one the type says is always qualified.
    let qualified (union: Type) =
        qualifiedOnes.GetOrAdd(
            union,
            fun union -> union.GetCustomAttributes(typeof<RequireQualifiedAccessAttribute>, true).Length > 0
        )

    /// The types of <paramref name="case"/>'s fields.
    let fieldsOf (case: UnionCaseInfo) =
        fieldTypes.GetOrAdd(
            (case.DeclaringType, case.Tag),
            fun _ -> case.GetFields() |> Array.map (fun field -> field.PropertyType)
        )
