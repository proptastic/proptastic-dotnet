namespace Proptastic.FSharp

open System
open System.Text
open System.Text.RegularExpressions

/// <summary>
/// The words of proptastic's own messages in F#: a hint, a refusal or a suggestion names C#'s
/// words, <c>.Allow("slow", "…")</c>, <c>Integers().AtLeast(10)</c>, and F# says them as its
/// words, <c>|> allow "slow" "…"</c>, <c>integers () |> Domain.atLeast 10</c>. A word C# calls
/// on what's before it, with its dot, follows a pipe in F#, as F#'s chain does; the rest of the
/// message, and what it quotes, stays as it is.
/// </summary>
module internal Hints =

    /// Where a word goes in F#, and so how it's written.
    type private Form =
        /// A function that makes a domain or steps: <c>integers ()</c>, <c>weighted …</c>.
        | Maker
        /// A function that takes its domains as a list: <c>oneOf [ any&lt;…&gt; (); … ]</c>.
        | Listed
        /// A refinement of a domain, in <c>Domain</c>: <c>Domain.atLeast 10</c>.
        | Refinement
        /// A word of the property's chain: <c>example …</c>, <c>allow "slow" "…"</c>.
        | Modifier
        /// A word that runs the property: <c>checkEquals</c>, <c>checkOrderingBy …</c>.
        | Running
        /// A union case of <c>Size</c>, a bound of a size: <c>AtMost 10</c>.
        | Case

    /// The domains of numbers and text, and the rest of the scalars: <c>Integers</c>.
    let private scalars =
        [
            "Integers"
            "Doubles"
            "Floats"
            "Decimals"
            "BigIntegers"
            "Strings"
            "Bytes"
            "Booleans"
        ]

    /// The domains that hold or pick others: <c>Lists</c>, <c>OneOf</c>.
    let private holders =
        [ "Lists"; "Sets"; "Maps"; "Optionals"; "Elements"; "Weighted"; "Recursive" ]

    /// The domains of dates and times: <c>Dates</c>, <c>Zones</c>.
    let private times =
        [ "Dates"; "Times"; "DateTimes"; "Instants"; "Durations"; "Offsets"; "Zones" ]

    /// The domains of identifiers and what the internet writes: <c>Uuids</c>, <c>Emails</c>.
    let private identifiers =
        [
            "Uuids"
            "Numerals"
            "LuhnNumbers"
            "Ibans"
            "Isins"
            "Isbns"
            "IpAddresses"
            "Emails"
            "Urls"
        ]

    /// What draws a type's values, steps or a spec, and the property: <c>Any</c>, <c>ForAll</c>.
    let private wholes = [ "Any"; "Steps"; "Spec"; "ForAll" ]

    /// What refines a number or a date: <c>Finite</c>, <c>On</c>.
    let private ranges = [ "Finite"; "Places"; "On"; "Every" ]

    /// What refines a string: <c>From</c>, <c>NonBlank</c>.
    let private texts =
        [ "From"; "Matching"; "NonBlank"; "SingleLine"; "LoneSurrogates" ]

    /// What bounds a size or a length: <c>OfSize</c>, <c>NonEmpty</c>.
    let private sizes =
        [ "AverageLength"; "AverageSize"; "OfSize"; "OfLength"; "NonEmpty" ]

    /// What any domain is refined by: <c>Map</c>, <c>Named</c>, <c>Edges</c>.
    let private shapes = [ "Map"; "Filter"; "FlatMap"; "Named"; "Excluding"; "Edges" ]

    /// How a value is written: <c>InBase64</c>, <c>WrittenAs</c>, <c>InZones</c>.
    let private writings =
        [
            "InBase64"
            "InHex"
            "UrlSafe"
            "Unpadded"
            "NonCanonical"
            "InSerials"
            "Mistyped"
            "WrittenAs"
            "InZones"
        ]

    /// The words of the property's chain: <c>Example</c>, <c>Follows</c>.
    let private modifiers =
        [
            "Example"
            "Examples"
            "Via"
            "Seed"
            "Tries"
            "Exhaustively"
            "InEveryState"
            "Omnistatewise"
            "Limit"
            "Allow"
            "Unreachable"
            "Threads"
            "Follows"
        ]

    /// A word as F# names its function: <c>integers</c> for <c>Integers</c>.
    let private lowered (word: string) =
        string (Char.ToLowerInvariant word[0]) + word.Substring 1

    /// Each C# word that F# says otherwise, by its name in C#: what F# writes, and its form.
    let private words =
        Map.ofList
            [
                for maker in scalars @ holders @ times @ identifiers @ wholes do
                    maker, (lowered maker, Maker)
                "OneOf", ("oneOf", Listed)
                "Domain", ("Domain.ofSource", Maker)
                "Thread", ("Steps.thread", Maker)
                "First", ("Steps.first", Maker)
                for refinement in ranges @ texts @ sizes @ shapes @ writings do
                    refinement, ("Domain." + lowered refinement, Refinement)
                "With", ("Domain.withMember", Refinement)
                for bound in [ "AtLeast"; "AtMost"; "GreaterThan"; "LessThan" ] do
                    bound, (bound, Case)
                for modifier in modifiers do
                    modifier, (lowered modifier, Modifier)
                "Id", ("withId", Modifier)
                "Step", ("Steps.step", Modifier)
                "When", ("Steps.onlyWhen", Modifier)
                "Invariant", ("Steps.invariant", Modifier)
                "CheckEquals", ("checkEquals", Running)
                "CheckOrdering", ("checkOrdering", Running)
            ]

    /// The words a message names alone, with no call: <c>in place of Require</c>.
    let private bare =
        Map.ofList
            [
                "Require", "require"
                "Allow", "allow"
                "Map", "Domain.map"
                "Filter", "Domain.filter"
                "FlatMap", "Domain.flatMap"
            ]

    /// The bound a C# size takes by its parameter's name, <c>atMost: 10</c>, as F#'s case.
    let private named =
        Regex(@"^(?<name>atLeast|atMost|greaterThan|lessThan): (?<value>.+)$", RegexOptions.Singleline)

    /// A C# lambda of one parameter, <c>source => …</c>, which F# writes <c>fun source -> …</c>.
    let private lambda =
        Regex(@"^(?<parameter>[A-Za-z_][A-Za-z0-9_]*) => (?<body>.+)$", RegexOptions.Singleline)

    let private limits =
        Regex(
            @"\b(?<keyword>int|long|short|sbyte|byte|uint|ulong|ushort|nint|nuint|double|float|decimal)\.(?<end>MaxValue|MinValue|Epsilon)\b"
        )

    /// The type F# names where C# names it by its keyword.
    let private types =
        Map.ofList
            [
                "int", ("Int32", "int")
                "long", ("Int64", "int64")
                "short", ("Int16", "int16")
                "sbyte", ("SByte", "sbyte")
                "byte", ("Byte", "byte")
                "uint", ("UInt32", "uint32")
                "ulong", ("UInt64", "uint64")
                "ushort", ("UInt16", "uint16")
                "nint", ("IntPtr", "nativeint")
                "nuint", ("UIntPtr", "unativeint")
                "double", ("Double", "float")
                "float", ("Single", "float32")
                "decimal", ("Decimal", "decimal")
                "string", ("String", "string")
                "bool", ("Boolean", "bool")
                "char", ("Char", "char")
            ]

    let private keywords =
        Regex(
            @"\b(?<keyword>int|long|short|sbyte|byte|uint|ulong|ushort|nint|nuint|double|float|decimal|string|bool|char)\b"
        )

    let private isWord (each: char) = Char.IsLetterOrDigit each || each = '_'

    /// Where the quoted text that opens at <paramref name="start"/> ends, just past its closing quote.
    let private pastQuote (text: string) (start: int) =
        let mutable at = start + 1

        while at < text.Length && text[at] <> '"' do
            at <- at + (if text[at] = '\\' then 2 else 1)

        min text.Length (at + 1)

    /// Where the brackets that open at <paramref name="start"/> close, just past it; or none.
    let private pastClose (text: string) (start: int) (opening: char) (closing: char) =
        let mutable depth = 0
        let mutable at = start
        let mutable ended = None

        while ended.IsNone && at < text.Length do
            let each = text[at]

            if each = '"' then
                at <- pastQuote text at
            else
                if each = opening then
                    depth <- depth + 1
                elif each = closing then
                    depth <- depth - 1

                    if depth = 0 then
                        ended <- Some(at + 1)

                at <- at + 1

        ended

    /// The arguments between a call's parentheses, each apart, the commas inside one kept.
    let private split (inside: string) =
        let parts = ResizeArray<string>()
        let mutable depth = 0
        let mutable from = 0
        let mutable at = 0

        while at < inside.Length do
            match inside[at] with
            | '"' -> at <- pastQuote inside at
            | '('
            | '['
            | '<' ->
                depth <- depth + 1
                at <- at + 1
            | ')'
            | ']'
            | '>' ->
                depth <- depth - 1
                at <- at + 1
            | ',' when depth = 0 ->
                parts.Add(inside.Substring(from, at - from).Trim())
                from <- at + 1
                at <- at + 1
            | _ -> at <- at + 1

        parts.Add(inside.Substring(from).Trim())
        List.ofSeq parts

    /// Whether <paramref name="argument"/> can follow a function without parentheses.
    let private atomic (argument: string) =
        argument = "…"
        || (argument.StartsWith "\"" && pastQuote argument 0 = argument.Length)
        || (argument.StartsWith "(" && pastClose argument 0 '(' ')' = Some argument.Length)
        || (argument.StartsWith "[" && pastClose argument 0 '[' ']' = Some argument.Length)
        || (not (argument.StartsWith "-")
            && argument |> Seq.forall (fun each -> isWord each || each = '.'))

    /// One argument as F# writes it: <c>Int32.MaxValue</c> for <c>int.MaxValue</c>, a size's
    /// bound as its case, <c>(AtMost …)</c>, a constructor without <c>new</c>, a lambda as
    /// <c>fun source -> …</c>.
    let private argument (csharp: string) =
        let bound = named.Match csharp
        let lambda = lambda.Match csharp

        let written =
            if bound.Success then
                let name = bound.Groups["name"].Value
                let value = bound.Groups["value"].Value
                string (Char.ToUpperInvariant name[0]) + name.Substring 1 + " " + value
            elif csharp.StartsWith "new " then
                csharp.Substring 4
            elif lambda.Success then
                "fun " + lambda.Groups["parameter"].Value + " -> " + lambda.Groups["body"].Value
            else
                csharp

        limits.Replace(written, fun limit -> fst types[limit.Groups["keyword"].Value] + "." + limit.Groups["end"].Value)

    let private wrapped (csharp: string) =
        let written = argument csharp
        if atomic written then written else $"({written})"

    /// A call's arguments as F# gives them, after its word: none, one, curried, or a tuple for
    /// <c>example</c>, which takes the draws as one.
    let private arguments (inside: string) (tupled: bool) =
        match split inside with
        | [ "" ] -> ""
        | [ only ] -> " " + wrapped only
        | many when tupled -> " (" + String.Join(", ", many |> List.map argument) + ")"
        | many -> " " + String.Join(" ", many |> List.map wrapped)

    /// A type argument as F# names it: <c>int64</c> for <c>long</c>.
    let private generic (csharp: string) =
        keywords.Replace(csharp, fun keyword -> snd types[keyword.Groups["keyword"].Value])

    /// The word at <paramref name="start"/>, an identifier: its end, its type arguments and its
    /// arguments, where it has them.
    let private call (text: string) (start: int) =
        let mutable at = start

        while at < text.Length && isWord text[at] do
            at <- at + 1

        let name = text.Substring(start, at - start)

        let typed, afterType =
            if at < text.Length && text[at] = '<' then
                match pastClose text at '<' '>' with
                | Some ended -> text.Substring(at, ended - at), ended
                | None -> "", at
            else
                "", at

        if afterType < text.Length && text[afterType] = '(' then
            match pastClose text afterType '(' ')' with
            | Some ended -> name, typed, Some(text.Substring(afterType + 1, ended - afterType - 2)), ended
            | None -> name, "", None, at
        else
            name, "", None, at

    /// A word, its type arguments and its arguments, where it stands at the start of a chain or alone.
    let rec private alone (name: string) (typed: string) (inside: string option) =
        let spelled, form = words[name]

        match form, inside with
        | _, None -> spelled
        | Listed, Some inside -> spelled + " [ " + String.Join("; ", split inside |> List.map listed) + " ]"
        | Maker, Some "" when name = "Integers" && typed <> "" -> $"integersOf{generic typed} ()"
        | Maker, Some "" -> $"{spelled}{generic typed} ()"
        | Maker, Some inside -> spelled + generic typed + arguments inside false
        | Running, Some "" -> spelled
        | Running, Some inside -> spelled + "By" + arguments inside false
        | _, Some inside -> spelled + arguments inside (name = "Example" || name = "Examples")

    /// One of a list's items as F# writes it: a word F# says otherwise, <c>any&lt;…&gt; ()</c>
    /// for <c>Any&lt;…&gt;()</c>, else as an argument is.
    and private listed (csharp: string) =
        match call csharp 0 with
        | name, typed, inside, ended when ended = csharp.Length && words.ContainsKey name -> alone name typed inside
        | _ -> argument csharp

    /// A word C# called on what was before it, with its dot: after a pipe in F#. A bound is a
    /// refinement there, <c>Domain.atLeast</c>, where alone it's a size's case.
    let private piped (name: string) (inside: string option) =
        match words[name], inside with
        | (_, Case), _ ->
            "|> Domain."
            + string (Char.ToLowerInvariant name[0])
            + name.Substring 1
            + (inside
               |> Option.map (fun inside -> arguments inside false)
               |> Option.defaultValue "")
        | (spelled, _), None -> spelled
        | _, Some _ -> "|> " + alone name "" inside

    /// The words C# chains after <paramref name="start"/>, <c>.AtLeast(10).AtMost(1)</c>, each
    /// after a pipe; and where they end.
    let private chained (text: string) (start: int) (written: StringBuilder) =
        let mutable at = start
        let mutable going = true

        while going && at + 1 < text.Length && text[at] = '.' && Char.IsUpper text[at + 1] do
            let name, typed, inside, ended = call text (at + 1)

            match Map.tryFind name words with
            | Some(_, (Refinement | Modifier | Case)) when typed = "" && inside.IsSome ->
                written.Append(" ").Append(piped name inside) |> ignore
                at <- ended
            | _ -> going <- false

        at

    /// The C# word that starts at <paramref name="at"/>, written into <paramref name="written"/> as
    /// F# says it, or as it is where F# says it no other way; where it ends.
    let private word (text: string) (at: int) (written: StringBuilder) =
        let name, typed, inside, ended = call text at

        match Map.tryFind name words, inside with
        | Some(_, Case), Some inside ->
            written.Append(name).Append(arguments inside false) |> ignore
            chained text ended written
        | Some(_, (Maker | Listed | Running)), Some _ ->
            written.Append(alone name typed inside) |> ignore
            chained text ended written
        | Some(_, Refinement), Some _ when typed = "" ->
            written.Append(alone name typed inside) |> ignore
            chained text ended written
        | _, None when bare.ContainsKey name && (ended >= text.Length || text[ended] <> '.') ->
            written.Append(bare[name]) |> ignore
            ended
        | _ ->
            written.Append(text, at, ended - at) |> ignore
            ended

    /// Whether the dot at <paramref name="at"/> starts a C# call on nothing the message writes,
    /// <c>.OfSize(atMost: …)</c>: after no word and no closing bracket.
    let private callsAlone (text: string) (at: int) (before: char) =
        text[at] = '.'
        && at + 1 < text.Length
        && Char.IsUpper text[at + 1]
        && not (isWord before)
        && before <> ')'

    /// The C# word called after the dot at <paramref name="at"/>, written into
    /// <paramref name="written"/> as F# pipes it, or the dot as it is; where it ends.
    let private pipedWord (text: string) (at: int) (written: StringBuilder) =
        let name, typed, inside, ended = call text (at + 1)

        match Map.tryFind name words with
        | Some(_, (Refinement | Modifier | Case)) when typed = "" ->
            written.Append(piped name inside) |> ignore
            chained text ended written
        | _ ->
            written.Append('.') |> ignore
            at + 1

    /// <paramref name="text"/>, a message of proptastic's own, its C# words in F#.
    let spoken (text: string) =
        let written = StringBuilder()
        let mutable at = 0

        while at < text.Length do
            let each = text[at]
            let before = if at = 0 then ' ' else text[at - 1]

            at <-
                if each = '"' then
                    let ended = pastQuote text at
                    written.Append(text, at, ended - at) |> ignore
                    ended
                elif Char.IsUpper each && not (isWord before) && before <> '.' then
                    word text at written
                elif callsAlone text at before then
                    pipedWord text at written
                else
                    written.Append(each) |> ignore
                    at + 1

        written.ToString()
