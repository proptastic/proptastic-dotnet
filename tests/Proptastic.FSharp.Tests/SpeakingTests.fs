module Proptastic.FSharp.Tests.SpeakingTests

open System
open Proptastic.FSharp
open Proptastic.Report
open Xunit

type Point = { X: int; Y: string }

type Shape =
    | Dot
    | Circle of float
    | Rect of float * float

[<RequireQualifiedAccess>]
type Signal =
    | Red
    | Amber of int

type Tree =
    | Leaf
    | Node of Tree * int * Tree

/// <paramref name="value"/> as a failure prints it and as a pin writes it, F#'s dialect spoken.
let private spoken (value: obj) =
    use _ =
        Dialect.Spoken(FSharpDialect [ (if isNull value then typeof<obj> else value.GetType()) ])

    Shown.Of(value).Flat,
    (match Shown.Written value with
     | null -> null
     | written -> written.Flat)

/// Each value is written as the F# beside it, which compiles, so a pin of it does.
let private writes (value: 'T) (source: string) =
    Assert.Equal(source, snd (spoken (box value)))

[<Fact>]
let ``F# lists, arrays and their items are written as F# writes them`` () =
    writes [ 0; 0 ] "[0; 0]"
    writes [ [ 1 ]; [] ] "[[1]; []]"
    writes [| 1; 2 |] "[|1; 2|]"
    writes [| 0x01uy; 0xFFuy |] "[|0x01uy; 0xFFuy|]"
    writes ([]: int list) "[]"

[<Fact>]
let ``options, results and nones inside are written as F# writes them`` () =
    writes (Some 1) "Some 1"
    writes (Some(-1)) "Some (-1)"
    writes (Some(Some 1)) "Some (Some 1)"
    writes [ None; Some 2 ] "[None; Some 2]"
    writes (ValueSome 3) "ValueSome 3"
    writes (Ok 1: Result<int, string>) "Ok 1"
    writes (Error "no": Result<int, string>) "Error \"no\""

[<Fact>]
let ``maps, sets and tuples are written as F# writes them`` () =
    writes (Map.ofList [ (2, "b"); (1, "a") ]) "map [(1, \"a\"); (2, \"b\")]"
    writes (set [ 3; 1 ]) "set [1; 3]"
    writes (1, "a") "(1, \"a\")"
    writes (struct (1, "a")) "struct (1, \"a\")"

[<Fact>]
let ``records and unions are written as F# writes them`` () =
    writes { X = 1; Y = "a" } "{ X = 1; Y = \"a\" }"
    writes {| A = 1 |} "{| A = 1 |}"
    writes Dot "Dot"
    writes (Circle 2.0) "Circle 2.0"
    writes (Circle -2.0) "Circle (-2.0)"
    writes (Rect(1.0, 2.0)) "Rect (1.0, 2.0)"
    writes Signal.Red "Signal.Red"
    writes (Signal.Amber 3) "Signal.Amber 3"
    writes (Node(Leaf, 1, Leaf)) "Node (Leaf, 1, Leaf)"
    writes [ Circle 1.0; Dot ] "[Circle 1.0; Dot]"

[<Fact>]
let ``numbers are written with F#'s suffixes and names`` () =
    writes 5 "5"
    writes 5L "5L"
    writes 5u "5u"
    writes 5UL "5UL"
    writes 5s "5s"
    writes 5us "5us"
    writes 5y "5y"
    writes 5uy "5uy"
    writes Int32.MaxValue "System.Int32.MaxValue"
    writes (Int64.MaxValue - 1L) "System.Int64.MaxValue - 1L"
    writes (Int32.MinValue + 2) "System.Int32.MinValue + 2"
    writes 0x10_0000 "0x10_0000"
    writes 2.0 "2.0"
    writes 1.0E-5 "1.0E-5"
    writes 1.5f "1.5f"
    writes nan "nan"
    writes -infinity "-infinity"
    writes infinityf "infinityf"
    writes 1.5M "1.5m"
    writes 12345678901234567890I "12345678901234567890I"

[<Fact>]
let ``text and other values are written as F# writes them`` () =
    writes "a\tb\u0007" "\"a\\tb\\u0007\""
    writes 'a' "'a'"
    writes true "true"
    writes (TimeSpan.FromSeconds 2.0) "TimeSpan.FromSeconds(2.0)"
    writes (TimeSpan.FromSeconds -1.0) "TimeSpan.FromSeconds(-1.0)"
    writes (TimeSpan.FromMilliseconds 250.0) "TimeSpan.FromMilliseconds(250.0)"
    writes (TimeSpan.FromTicks 7L) "TimeSpan.FromTicks(7L)"
    writes TimeSpan.Zero "TimeSpan.Zero"
    writes DayOfWeek.Monday "DayOfWeek.Monday"

[<Fact>]
let ``a failure prints F#'s forms, numbers as they read`` () =
    Assert.Equal("[0; 0]", fst (spoken [ 0; 0 ]))
    Assert.Equal("Int32.MaxValue", fst (spoken Int32.MaxValue))
    Assert.Equal("5", fst (spoken 5L))
    Assert.Equal("{ X = 1; Y = \"a\" }", fst (spoken { X = 1; Y = "a" }))

[<Fact>]
let ``a draw that's None, null at run time, is printed as None`` () =
    use _ = Dialect.Spoken(FSharpDialect [ typeof<int option> ])
    Assert.Equal("None", Shown.Of(null).Flat)

[<Fact>]
let ``a C# null among F# draws is printed as null`` () =
    use _ = Dialect.Spoken(FSharpDialect [ typeof<string>; typeof<int option> ])
    Assert.Equal("null", Shown.Of(null).Flat)

[<Fact>]
let ``outside F#'s dialect values are printed as C# prints them`` () =
    Assert.Equal("[0, 0]", Shown.Of(ResizeArray [ 0; 0 ]).Flat)
