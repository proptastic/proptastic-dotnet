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
