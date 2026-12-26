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

/// How F# writes the numbers C#'s rules spell: suffixes for C#'s casts, F#'s names for bounds.
module internal Numbers =

    /// The suffix F# writes a whole number of the type C# names <paramref name="keyword"/> with.
    let private suffixes =
        Map.ofList
            [
                "int", ""
                "long", "L"
                "uint", "u"
                "ulong", "UL"
                "short", "s"
                "ushort", "us"
                "sbyte", "y"
                "byte", "uy"
                "nint", "n"
                "nuint", "un"
            ]

    /// The type F# names where C# names it by its keyword.
    let private types =
        Map.ofList
            [
                "int", "Int32"
                "long", "Int64"
                "uint", "UInt32"
                "ulong", "UInt64"
                "nint", "IntPtr"
                "nuint", "UIntPtr"
                "Int128", "Int128"
                "UInt128", "UInt128"
            ]

    let private bound =
        Regex(@"^(?<keyword>\w+)\.(?<end>MaxValue|MinValue)(?: (?<sign>[-+]) (?<offset>\d+))?$")

    // Over rule 16's complexity of 10 when the limit came: recorded, to split.
    // fsharplint:disable-next-line CyclomaticComplexity
    /// The keyword C# has for <paramref name="value"/>'s type.
    let private keyword (value: obj) =
        match value with
        | :? int -> "int"
        | :? int64 -> "long"
        | :? uint32 -> "uint"
        | :? uint64 -> "ulong"
        | :? int16 -> "short"
        | :? uint16 -> "ushort"
        | :? sbyte -> "sbyte"
        | :? byte -> "byte"
        | :? nativeint -> "nint"
        | :? unativeint -> "nuint"
        | _ -> value.GetType().Name

    /// <paramref name="shown"/>, a whole number as C#'s rules show it, in F#: <c>Int32.MaxValue</c>
    /// in a failure, <c>System.Int32.MaxValue - 3</c> in a pin, each literal with F#'s suffix.
    let whole (value: obj) (shown: string) (written: bool) =
        let keyword = keyword value

        let suffix =
            if written then
                suffixes |> Map.tryFind keyword |> Option.defaultValue ""
            else
                ""

        let named = bound.Match shown

        if named.Success then
            let space = if written then "System." else ""
            let typeName = types |> Map.tryFind keyword |> Option.defaultValue keyword
            let offset = named.Groups["offset"]

            let rest =
                if offset.Success then
                    let sign = named.Groups["sign"].Value
                    $" {sign} {offset.Value}{suffix}"
                else
                    ""

            let ending = named.Groups["end"].Value
            $"{space}{typeName}.{ending}{rest}"
        elif written && (keyword = "Int128" || keyword = "UInt128") then
            $"System.{keyword}.Parse(\"{Convert.ToString(value, CultureInfo.InvariantCulture)}\")"
        else
            shown + suffix

    /// A float as F# writes it: <c>nan</c>, <c>-infinity</c>, <c>1.0E-5</c>, a float32 with its <c>f</c>.
    let floating (number: float) (shown: string) (single: bool) (written: bool) =
        let suffix = if single then "f" else ""

        if Double.IsNaN number then
            "nan" + suffix
        elif Double.IsPositiveInfinity number then
            "infinity" + suffix
        elif Double.IsNegativeInfinity number then
            "-infinity" + suffix
        elif written then
            shown + suffix
        else
            shown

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

    let private map (child: obj -> Spelled) (value: obj) (kind: Type) (written: bool) =
        let arguments = kind.GetGenericArguments()
        let pairs = entries value
        let keys = each child arguments[0] (pairs |> Seq.map fst)
        let values = each child arguments[1] (pairs |> Seq.map snd)

        match keys, values with
        | Some keys, Some values ->
            let spelled = List.map2 (fun key item -> commas "(" [ key; item ] ")") keys values
            Spoken(semis "map [" spelled "]")
        | _ -> NoLiteral

    // Over rule 16's 4 parameters when the limit came: recorded, to name a type for.
    // fsharplint:disable-next-line MaxNumberOfFunctionParameters
    let private listed (child: obj -> Spelled) (value: obj) (kind: Type) (opening: string) (closing: string) =
        match each child (elementOf kind) (value :?> IEnumerable |> Seq.cast<obj>) with
        | Some spelled -> Spoken(semis opening spelled closing)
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
            listed child value kind "[" "]"
        elif isOf typedefof<Set<int>> kind then
            listed child value kind "set [" "]"
        elif isOf typedefof<Map<int, int>> kind then
            map child value kind written
        elif kind = typeof<byte array> then
            bytes (value :?> byte array) written
        elif kind.IsArray && kind.GetArrayRank() = 1 then
            listed child value kind "[|" "|]"
        elif written && isOf typedefof<List<obj>> kind then
            listed child value kind "ResizeArray [" "]"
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
