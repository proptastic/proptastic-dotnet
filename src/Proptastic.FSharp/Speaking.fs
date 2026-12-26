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

/// What F# makes of a value: its own form, no literal for it, or none of its own, for C#'s rules.
type internal Spoken =
    | Spoken of Spelled
    | NoLiteral
    | NotMine

/// The forms F# has for a value, as a failure prints it and a pin writes it.
module internal Forms =

    let private definition (value: Type) =
        if value.IsGenericType then
            value.GetGenericTypeDefinition()
        else
            null

    let private isOf (generic: Type) (value: Type) = definition value = generic

    /// A type's name as F# writes it, without a generic's arity.
    let private named (value: Type) =
        let name = value.Name
        let tick = name.IndexOf '`'
        if tick < 0 then name else name.Substring(0, tick)

    let private flags = BindingFlags.Public ||| BindingFlags.NonPublic

    /// Whether <paramref name="spelled"/> can follow a case's name or <c>Some</c> without parentheses.
    let atomic (spelled: Spelled) =
        match spelled with
        | :? Items as items -> List.contains items.Open [ "["; "[|"; "{ "; "{| "; "(" ]
        | :? Text as text ->
            let value = text.Value

            value.StartsWith "\""
            || value.StartsWith "'"
            || (not (value.StartsWith "-")
                && value
                   |> Seq.forall (fun each -> Char.IsLetterOrDigit each || each = '.' || each = '_' || each = '-'))
        | _ -> false

    /// <paramref name="spelled"/> as an argument: in parentheses unless it's atomic.
    let argument (spelled: Spelled) : Spelled =
        if atomic spelled then
            spelled
        else
            Items("(", [| spelled |], ")")

    /// A name, then its argument: <c>Some 1</c>, <c>Circle (-2.0)</c>.
    let applied (name: string) (spelled: Spelled) : Spelled = Field(name + " ", argument spelled)

    /// Items F# separates with semicolons: <c>[0; 0]</c>.
    let semis (opening: string) (each: Spelled list) (closing: string) : Spelled =
        Items(opening, ResizeArray each, closing, "; ")

    /// Items F# separates with commas: a tuple's.
    let commas (opening: string) (each: Spelled list) (closing: string) : Spelled =
        Items(opening, ResizeArray each, closing)

    /// A value of a type that holds null as a value of its own, as F#'s <c>None</c>: it, typed.
    let private typedNull (held: Type) : Spelled option =
        if isNull held then None
        elif isOf typedefof<option<obj>> held then Some(Text "None")
        elif held = typeof<unit> then Some(Text "()")
        else None

    /// The values the reader <paramref name="child"/> gives each of <paramref name="items"/>, each
    /// <paramref name="held"/> by its type, so a <c>None</c> inside reads as one; none where one has no literal.
    let private each (child: obj -> Spelled) (held: Type) (items: obj seq) =
        let spelled =
            items
            |> Seq.map (fun item ->
                if isNull item then
                    typedNull held |> Option.defaultWith (fun () -> child item)
                else
                    child item)
            |> List.ofSeq

        if spelled |> List.exists isNull then None else Some spelled

    let private elementOf (value: Type) =
        if value.IsArray then value.GetElementType()
        elif value.IsGenericType then value.GetGenericArguments()[0]
        else typeof<obj>

    let private fields (child: obj -> Spelled) (types: Type seq) (values: obj seq) =
        let spelled =
            Seq.zip types values
            |> Seq.map (fun (held, item) ->
                if isNull item then
                    typedNull held |> Option.defaultWith (fun () -> child item)
                else
                    child item)
            |> List.ofSeq

        if spelled |> List.exists isNull then None else Some spelled

    let private union (child: obj -> Spelled) (value: obj) (kind: Type) =
        let case, values = Reflected.unionFields value kind
        let union = case.DeclaringType

        let name =
            if Reflected.qualified union then
                $"{named union}.{case.Name}"
            else
                case.Name

        match fields child (Reflected.fieldsOf case) values with
        | None -> NoLiteral
        | Some [] -> Spoken(Text name)
        | Some [ only ] -> Spoken(applied name only)
        | Some many -> Spoken(Field(name + " ", commas "(" many ")"))

    let private record (child: obj -> Spelled) (value: obj) (kind: Type) =
        let members = FSharpType.GetRecordFields(kind, true)
        let anonymous = kind.Name.Contains "AnonymousType"
        let opening, closing = if anonymous then "{| ", " |}" else "{ ", " }"

        match
            fields
                child
                (members |> Seq.map (fun field -> field.PropertyType))
                (FSharpValue.GetRecordFields(value, true))
        with
        | None -> NoLiteral
        | Some spelled ->
            let named =
                Seq.zip members spelled
                |> Seq.map (fun (field, item) -> Field(field.Name + " = ", item) :> Spelled)
                |> List.ofSeq

            Spoken(semis opening named closing)

    let private tuple (child: obj -> Spelled) (value: obj) (kind: Type) =
        match fields child (FSharpType.GetTupleElements kind) (FSharpValue.GetTupleFields value) with
        | None -> NoLiteral
        | Some spelled when kind.IsValueType -> Spoken(commas "struct (" spelled ")")
        | Some spelled -> Spoken(commas "(" spelled ")")

    /// A map's entries in key order, as F#'s map keeps them.
    let private entries (value: obj) =
        [
            for entry in value :?> IEnumerable do
                let kind = entry.GetType()
                kind.GetProperty("Key").GetValue entry, kind.GetProperty("Value").GetValue entry
        ]

    let private map (child: obj -> Spelled) (value: obj) (kind: Type) =
        let arguments = kind.GetGenericArguments()
        let pairs = entries value
        let keys = each child arguments[0] (pairs |> Seq.map fst)
        let values = each child arguments[1] (pairs |> Seq.map snd)

        match keys, values with
        | Some keys, Some values ->
            let spelled = List.map2 (fun key item -> commas "(" [ key; item ] ")") keys values
            Spoken(semis "map [" spelled "]")
        | _ -> NoLiteral

    /// What a collection's items are written between: <c>[</c> and <c>]</c> for a list.
    type private Brackets = { Opening: string; Closing: string }

    let private listed (child: obj -> Spelled) (value: obj) (kind: Type) (brackets: Brackets) =
        match each child (elementOf kind) (value :?> IEnumerable |> Seq.cast<obj>) with
        | Some spelled -> Spoken(semis brackets.Opening spelled brackets.Closing)
        | None -> NoLiteral

    let private bytes (value: byte array) (written: bool) =
        let suffix = if written then "uy" else ""

        let spelled =
            value
            |> Seq.map (fun octet ->
                Text("0x" + octet.ToString("X2", CultureInfo.InvariantCulture) + suffix) :> Spelled)
            |> List.ofSeq

        Spoken(semis "[|" spelled "|]")

    // Over rule 16's complexity of 10 when the limit came: recorded, to split.
    // fsharplint:disable-next-line CyclomaticComplexity
    let private collection (child: obj -> Spelled) (value: obj) (kind: Type) (written: bool) =
        if isOf typedefof<list<obj>> kind then
            listed child value kind { Opening = "["; Closing = "]" }
        elif isOf typedefof<Set<int>> kind then
            listed child value kind { Opening = "set ["; Closing = "]" }
        elif isOf typedefof<Map<int, int>> kind then
            map child value kind
        elif kind = typeof<byte array> then
            bytes (value :?> byte array) written
        elif kind.IsArray && kind.GetArrayRank() = 1 then
            listed child value kind { Opening = "[|"; Closing = "|]" }
        elif written && isOf typedefof<List<obj>> kind then
            listed
                child
                value
                kind
                {
                    Opening = "ResizeArray ["
                    Closing = "]"
                }
        elif written && (value :? IDictionary || isOf typedefof<HashSet<obj>> kind) then
            NoLiteral
        else
            NotMine

    let private option (child: obj -> Spelled) (value: obj) (kind: Type) =
        let case, values = Reflected.unionFields value kind
        let held = kind.GetGenericArguments()[0]

        match values with
        | [||] -> Spoken(Text case.Name)
        | _ ->
            match fields child [ held ] values with
            | Some [ only ] -> Spoken(applied case.Name only)
            | _ -> NoLiteral

    /// An enum as F# writes it: its names joined by <c>|||</c>, or its number as an <c>enum</c>.
    let private enumerated (value: Enum) =
        let kind = value.GetType()
        let shown = value.ToString()

        if Char.IsDigit shown[0] || shown.StartsWith "-" then
            let underlying =
                Convert.ChangeType(value, Enum.GetUnderlyingType kind, CultureInfo.InvariantCulture)

            Spoken(Text $"enum<{kind.Name}> ({Convert.ToString(underlying, CultureInfo.InvariantCulture)})")
        else
            let names = shown.Split ", " |> Array.map (fun name -> $"{kind.Name}.{name}")
            Spoken(Text(String.Join(" ||| ", names)))

    /// A duration as F# writes it: in whole seconds or milliseconds where it's one, as C# does,
    /// with the float those take, else in ticks.
    let private duration (span: TimeSpan) =
        let invariant (whole: int64) =
            whole.ToString(CultureInfo.InvariantCulture)

        if span = TimeSpan.Zero then
            "TimeSpan.Zero"
        elif span.Ticks % TimeSpan.TicksPerSecond = 0L then
            $"TimeSpan.FromSeconds({invariant (span.Ticks / TimeSpan.TicksPerSecond)}.0)"
        elif span.Ticks % TimeSpan.TicksPerMillisecond = 0L then
            $"TimeSpan.FromMilliseconds({invariant (span.Ticks / TimeSpan.TicksPerMillisecond)}.0)"
        else
            $"TimeSpan.FromTicks({invariant span.Ticks}L)"

    let private number (value: obj) (written: bool) =
        match value with
        | :? float as number -> Spoken(Text(Numbers.floating number (Floating.Shown number) false written))
        | :? float32 as number -> Spoken(Text(Numbers.floating (float number) (Floating.Shown number) true written))
        | :? bigint as number when written -> Spoken(Text(number.ToString(CultureInfo.InvariantCulture) + "I"))
        | :? TimeSpan as span when written -> Spoken(Text(duration span))
        | :? Enum as named when written -> enumerated named
        | _ ->
            let whole = WholeNumbers.Of value

            if whole.HasValue then
                let struct (shown, _) = whole.Value
                Spoken(Text(Numbers.whole value shown written))
            else
                NotMine

    /// A handle a step as a value holds: shown by its name and number, <c>account1</c>, and
    /// written as a pin names it, <c>Handle("account", 1)</c>.
    let private handle (kept: KeptHandle) (written: bool) =
        if written then
            let number = kept.Number.ToString(CultureInfo.InvariantCulture)
            Spoken(Text $"Handle({Escaping.Quoted kept.Name}, {number})")
        else
            Spoken(Text(string kept))

    /// <paramref name="value"/> in F#, its parts each by <paramref name="child"/>; or written, as
    /// source, where <paramref name="written"/>.
    let spoken (child: obj -> Spelled) (value: obj) (written: bool) =
        let kind = value.GetType()

        match number value written with
        | NotMine when (value :? KeptHandle) -> handle (value :?> KeptHandle) written
        | NotMine ->
            if isOf typedefof<option<obj>> kind || isOf typedefof<voption<obj>> kind then
                option child value kind
            elif isOf typedefof<Result<obj, obj>> kind then
                option child value kind
            elif Reflected.isRecord kind then
                record child value kind
            elif FSharpType.IsTuple kind then
                tuple child value kind
            else
                match collection child value kind written with
                | NotMine when Reflected.isUnion kind -> union child value kind
                | other -> other
        | spoken -> spoken
