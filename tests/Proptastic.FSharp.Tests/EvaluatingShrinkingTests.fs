/// "Evaluating Shrinking" (arXiv 2608.09935), as Rust's benchmark and the C# tests have it, task
/// for task, its inputs drawn in F#'s own words: unions by any<'T>, and well-formed trees and terms
/// by recursive and domain { }. The programs, their bugs and the harness are the C# tests', shared.
/// Every day a few tasks from one seed each, held to how many end at a smallest failure today;
/// PROPTASTIC_CHALLENGE_SEEDS=20 measures them all, as `just evaluating` does.
module Proptastic.FSharp.Tests.EvaluatingShrinkingTests

open System
open Proptastic
open Proptastic.Evaluating
open Proptastic.FSharp
open Xunit

/// A flag raised with chance <paramref name="chance"/>, as Rust's source.flag(p) draws one.
let private flag (chance: float) =
    Domain.ofSource (fun source -> source.Flag chance)

/// One of the options a well-formed draw may pick, the first the simplest: no choice where there's one.
let private pick (options: Collections.Generic.List<'T>) =
    if options.Count = 1 then
        domain { return options[0] }
    else
        domain {
            let! at = integers () |> Domain.atLeast 0 |> Domain.atMost (options.Count - 1)
            return options[at]
        }

module private Trees =

    type Painted =
        | Red
        | Black

    /// A search tree's type as a person has it, whose any<'T> draws its trees.
    type Bst =
        | Empty
        | Node of Bst * int * int * Bst

    /// A red-black tree's type as a person has it.
    type Rbt =
        | Empty
        | Node of Painted * Rbt * int * int * Rbt

    let rec ofBst tree =
        match tree with
        | Bst.Empty -> Tree.E
        | Bst.Node(left, key, value, right) -> Tree.Node(ofBst left, struct (key, value), ofBst right)

    let rec ofRbt tree =
        match tree with
        | Rbt.Empty -> Tree.E
        | Rbt.Node(painted, left, key, value, right) ->
            let colour = if painted = Red then Colour.Red else Colour.Black
            Tree.Coloured(Nullable colour, ofRbt left, struct (key, value), ofRbt right)

    /// A search tree, each branch told the room for its keys and how many levels are left.
    let validBst =
        recursive (TreeWays.All, TreeWays.Levels) (fun (struct (low, high), levels) inner ->
            if low > high || levels = 0 then
                domain { return Tree.E }
            else
                domain {
                    let! grows = flag TreeWays.Grows

                    if not grows then
                        return Tree.E
                    else
                        let! key = TreeWays.Key(struct (low, high))
                        let! value = integers ()
                        let! left = inner (struct (low, int64 key - 1L), levels - 1)
                        let! right = inner (struct (int64 key + 1L, high), levels - 1)
                        return Tree.Node(left, struct (key, value), right)
                })

    /// A red-black tree with as many black nodes on each way down as it's told, each branch told
    /// the room for its keys, its own height and whether its top may be red, which it is only where
    /// a red one fits.
    let validRbt (height: int) =
        recursive
            (TreeWays.All, struct (height, false))
            (fun (room: struct (int64 * int64), struct (tall, mayBeRed)) inner ->
                let struct (low, high) = TreeWays.Middle(room, tall)

                domain {
                    let! isRed =
                        if mayBeRed && low <= high then
                            flag 0.5
                        else
                            domain { return false }

                    if not isRed && tall = 0 then
                        return Tree.E
                    else
                        let struct (colour, below) = TreeWays.Below(isRed, tall)
                        let struct (belowHeight, _) = below
                        let struct (roomLow, roomHigh) = room
                        let! key = TreeWays.Key(TreeWays.Middle(room, belowHeight))
                        let! value = integers ()
                        let! left = inner (struct (roomLow, int64 key - 1L), below)
                        let! right = inner (struct (int64 key + 1L, roomHigh), below)
                        return Tree.Coloured(Nullable colour, left, struct (key, value), right)
                })

    let trees (program: TreeProgram) (way: TreeWay) : Domain<Tree> =
        match way with
        | TreeWay.Any when program.Coloured -> any<Rbt>() |> Domain.map ofRbt
        | TreeWay.Any -> any<Bst>() |> Domain.map ofBst
        | TreeWay.Valid when program.Coloured ->
            domain {
                let! height = integersOf<uint32>() |> Domain.atMost TreeWays.Tallest
                return! validRbt (int height)
            }
        | TreeWay.Valid -> validBst
        | _ ->
            let entries =
                domain {
                    let! key = integers ()
                    and! value = integers ()
                    return struct (key, value)
                }

            lists entries |> Domain.map program.Built

module private Lambda =
    open Proptastic.Evaluating.Lambda

    /// The types as a person has them, whose any<'T> draws the terms.
    type AnyType =
        | Bool
        | Fun of AnyType * AnyType

    type AnyTerm =
        | Var of uint32
        | Bool of bool
        | Abs of AnyType * AnyTerm
        | App of AnyTerm * AnyTerm

    let rec ofType ty =
        match ty with
        | AnyType.Bool -> Type.Bool
        | Fun(from, ``to``) -> Type.Fun(ofType from, ofType ``to``)

    /// One past an int is bound by nothing, as the most an int holds isn't either.
    let index (n: uint32) =
        if n > uint32 Int32.MaxValue then Int32.MaxValue else int n

    let rec ofTerm term : Term =
        match term with
        | Var n -> Lambda.Var(index n)
        | AnyTerm.Bool b -> BoolTerm b
        | Abs(from, body) -> Lambda.Abs(ofType from, ofTerm body)
        | App(function', argument) -> Lambda.App(ofTerm function', ofTerm argument)

    /// A type, each branch told how many levels are left.
    let validType =
        recursive TermWays.TypeLevels (fun levels inner ->
            if levels = 0 then
                domain { return Type.Bool }
            else
                domain {
                    let! grows = flag TermWays.TypeGrows

                    if not grows then
                        return Type.Bool
                    else
                        let! from = inner (levels - 1)
                        let! ``to`` = inner (levels - 1)
                        return Type.Fun(from, ``to``)
                })

    /// A term of the type, each branch told the binders' types around it, the type to have, and
    /// how many levels are left.
    let validTerm (ty: Type) =
        recursive (([||]: Type array), ty, TermWays.Levels) (fun (around, wanted, levels) inner ->
            let tops = TermWays.Tops(around, wanted, levels)

            domain {
                let! at = integers () |> Domain.atLeast 0 |> Domain.atMost (tops.Count - 1)
                let top = tops[at]

                match top.Kind, wanted with
                | "var", _ -> return Lambda.Var top.N :> Term
                | "bool", _ -> return BoolTerm top.B
                | "abs", (:? FunType as fn) ->
                    let! body = inner (Array.append around [| fn.From |], fn.To, levels)
                    return Lambda.Abs(fn.From, body)
                | _ ->
                    let! argument = validType
                    let! function' = inner (around, Type.Fun(argument, wanted), levels - 1)
                    let! given = inner (around, argument, levels - 1)
                    return Lambda.App(function', given)
            })

    let terms (way: TermWay) : Domain<Term> =
        match way with
        | TermWay.Any -> any<AnyTerm>() |> Domain.map ofTerm
        | _ ->
            domain {
                let! ty = validType
                return! validTerm ty
            }

    let ways = TermWays(Func<TermWay, Domain<Term>> terms)

module private SystemF =
    open Proptastic.Evaluating.SystemF

    /// The types as a person has them, whose any<'T> draws the terms.
    type AnyType =
        | Top
        | TVar of uint32
        | Arr of AnyType * AnyType
        | All of AnyType * AnyType

    type AnyTerm =
        | Var of uint32
        | Abs of AnyType * AnyTerm
        | App of AnyTerm * AnyTerm
        | TAbs of AnyType * AnyTerm
        | TApp of AnyTerm * AnyType

    let rec ofType ty : Type =
        match ty with
        | Top -> Type.Top
        | TVar n -> SystemF.TVar(Lambda.index n)
        | Arr(from, ``to``) -> SystemF.Arr(ofType from, ofType ``to``)
        | All(bound, body) -> SystemF.All(ofType bound, ofType body)

    let rec ofTerm term : Term =
        match term with
        | Var n -> SystemF.Var(Lambda.index n)
        | Abs(from, body) -> SystemF.Abs(ofType from, ofTerm body)
        | App(function', argument) -> SystemF.App(ofTerm function', ofTerm argument)
        | TAbs(bound, body) -> SystemF.TAbs(ofType bound, ofTerm body)
        | TApp(function', ty) -> SystemF.TApp(ofTerm function', ofType ty)

    /// A type whose variables are all among the binders around it, each branch told how many there
    /// are and how many levels are left.
    let validType (binders: int) =
        recursive (binders, FsubWays.TypeLevels) (fun (binders, levels) inner ->
            domain {
                let! top = pick (FsubWays.TypeTops(binders, levels))

                match top.Kind with
                | "top" -> return Type.Top
                | "var" -> return SystemF.TVar top.N :> Type
                | "arr" ->
                    let! from = inner (binders, levels - 1)
                    let! ``to`` = inner (binders, levels - 1)
                    return SystemF.Arr(from, ``to``)
                | _ ->
                    let! bound = inner (binders, levels - 1)
                    let! body = inner (binders + 1, levels - 1)
                    return SystemF.All(bound, body)
            })

    /// A type to ask for a term of: the widest in place of one that no term has.
    let wanted (around: Around) =
        domain {
            let! ty = validType around.Bounds.Count
            return if FsubWays.HasTerm(around, ty) then ty else Type.Top
        }

    // Over rule 16's 25 lines when the limit came: recorded, to split.
    // fsharplint:disable-next-line MaxLinesInFunction
    /// A term of a type below the one told, which has one, each branch told the binders around it,
    /// the type to be below, and how many levels are left.
    let validTerm (around: Around) (ty: Type) =
        // Over rule 16's 25 lines when the limit came: recorded, to split.
        // fsharplint:disable-next-line MaxLinesInLambdaFunction
        recursive (around, ty, FsubWays.Levels) (fun (around: Around, ty: Type, levels) inner ->
            let within (place: Around) (asked: Type) deep = inner (place, asked, deep)
            let types = validType around.Bounds.Count

            domain {
                let! top = pick (FsubWays.Tops(around, ty, levels))

                match top.Kind, ty with
                | "var", _ -> return SystemF.Var top.N :> Term
                | "abs", (:? Arr as arrow) ->
                    let! body = within (around.WithVar arrow.From) arrow.To levels
                    return SystemF.Abs(arrow.From, body)
                | "abs", _ ->
                    let! from = types
                    let! body = within (around.WithVar from) Type.Top (max (levels - 1) 0)
                    return SystemF.Abs(from, body)
                | "tabs", (:? All as all) ->
                    let! body = within (around.WithBound all.Bound) all.Body levels
                    return SystemF.TAbs(all.Bound, body)
                | "tabs", _ ->
                    let! bound = types
                    let! body = within (around.WithBound bound) Type.Top (levels - 1)
                    return SystemF.TAbs(bound, body)
                | "app", _ ->
                    let! from = wanted around
                    let! function' = within around (SystemF.Arr(from, ty)) (levels - 1)
                    let! argument = within around from (levels - 1)
                    return SystemF.App(function', argument)
                | _ ->
                    let! argument = types
                    let! whole = pick (FsubWays.Functions(around, argument, ty))
                    let! function' = within around whole (levels - 1)
                    return SystemF.TApp(function', argument)
            })

    let terms (way: TermWay) : Domain<Term> =
        match way with
        | TermWay.Any -> any<AnyTerm>() |> Domain.map ofTerm
        | _ ->
            domain {
                let around = Around.Nothing ""
                let! ty = wanted around
                return! validTerm around ty
            }

    let ways = FsubWays(Func<TermWay, Domain<Term>> terms)

let private bst =
    Harness(TreeProgram.Bst, TreeWays(TreeProgram.Bst, Func<_, _, _> Trees.trees))

let private rbt =
    Harness(TreeProgram.Rbt, TreeWays(TreeProgram.Rbt, Func<_, _, _> Trees.trees))

let private lambda = Harness(Lambda.Stlc.Program, Lambda.ways)

let private systemF = Harness(SystemF.Fsub.Program, SystemF.ways)

/// Holds that at least <paramref name="least"/> of the everyday tasks end at a smallest failure, as many as do today.
let private reaches least (reached: int) =
    if not Measuring.Seeds.HasValue then
        Assert.True(reached >= least, $"{reached} of the tasks ended at a smallest failure, not {least}")

[<Fact>]
let ``search trees of any shape shrink`` () = bst.Measure TreeWay.Any |> reaches 10

[<Fact>]
let ``valid search trees shrink`` () = bst.Measure TreeWay.Valid |> reaches 13

[<Fact>]
let ``search trees built by inserts shrink`` () = bst.Measure TreeWay.Built |> reaches 14

[<Fact>]
let ``red-black trees of any shape shrink`` () = rbt.Measure TreeWay.Any |> reaches 7

[<Fact>]
let ``valid red-black trees shrink`` () = rbt.Measure TreeWay.Valid |> reaches 8

[<Fact>]
let ``red-black trees built by inserts shrink`` () = rbt.Measure TreeWay.Built |> reaches 7

[<Fact>]
let ``lambda terms of any shape shrink`` () =
    lambda.Measure TermWay.Any |> reaches 13

[<Fact>]
let ``well-typed lambda terms shrink`` () =
    lambda.Measure TermWay.Valid |> reaches 12

/// Only measured, as hardly any term drawn by type has a type: a hundred thousand tries seldom
/// find a failure, so every day it would shrink nothing.
[<Fact>]
let ``system F terms of any shape shrink`` () =
    if Measuring.Seeds.HasValue then
        systemF.Measure TermWay.Any |> ignore

[<Fact>]
let ``well-typed system F terms shrink`` () =
    systemF.Measure TermWay.Valid |> reaches 6

/// The tasks whose answer <paramref name="fsharp"/> draws from other choices than
/// <paramref name="csharp"/> does, drawn either way of <paramref name="all"/>, each with both.
let private differ
    (fsharp: IWays<'Input, 'Way>)
    (csharp: IWays<'Input, 'Way>)
    (tasks: Planted<'Input> seq)
    (all: 'Way list)
    : string list =
    let spelled (ways: IWays<'Input, 'Way>) task way =
        match Replays.ChoicesOf(ways, way, task, task.Printed) with
        | null -> "none"
        | choices -> Replays.Text choices

    [
        for task in tasks do
            if not (isNull (box task.Printed)) then
                for way in all do
                    if spelled fsharp task way <> spelled csharp task way then
                        $"{way} {task}: {spelled fsharp task way}, not {spelled csharp task way}"
    ]

/// F#'s ways draw each answer from the choices C#'s draw it from, or neither can, so a miss is
/// the shrinker's or the order of the choices, the same as in C#.
[<Fact>]
let ``every answer is drawn from the choices it is in C#`` () =
    let trees (program: TreeProgram) =
        differ
            (TreeWays(program, Func<_, _, _> Trees.trees))
            (CSharpTreeWays.For program)
            (program.Tasks())
            [ TreeWay.Any; TreeWay.Valid; TreeWay.Built ]

    let terms = [ TermWay.Any; TermWay.Valid ]
    Assert.Equal<string list>([], trees TreeProgram.Bst)
    Assert.Equal<string list>([], trees TreeProgram.Rbt)
    Assert.Equal<string list>([], differ Lambda.ways Lambda.CSharpTermWays.Ways (Lambda.Stlc.Program.Tasks()) terms)
    Assert.Equal<string list>([], differ SystemF.ways SystemF.CSharpFsubWays.Ways (SystemF.Fsub.Program.Tasks()) terms)
