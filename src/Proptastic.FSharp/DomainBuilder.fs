namespace Proptastic.FSharp

open System
open System.Collections.Generic
open System.Reflection
open System.Threading.Tasks
open Microsoft.FSharp.Linq.RuntimeHelpers
open Microsoft.FSharp.Quotations
open Microsoft.FSharp.Reflection
open Proptastic
open Proptastic.FSharp

/// <summary>
/// The <c>domain { }</c> computation expression: <c>let!</c> draws as <c>Domain.flatMap</c> does,
/// and <c>let! … and! …</c> as C#'s <c>Domain(a, b, make)</c>, each part in a field's span.
/// </summary>
[<Sealed>]
type DomainBuilder internal () =
    member _.Bind(domain: Domain<'T>, pick: 'T -> Domain<'U>) : Domain<'U> =
        domain.FlatMap(Func<'T, Domain<'U>>(pick))

    member _.BindReturn(domain: Domain<'T>, make: 'T -> 'U) : Domain<'U> = domain.Map(Func<'T, 'U>(make))

    member _.Return(value: 'T) : Domain<'T> = Properties.Domain<'T>(fun _ -> value)

    member _.ReturnFrom(domain: Domain<'T>) : Domain<'T> = domain

    member _.MergeSources(first: Domain<'T1>, second: Domain<'T2>) : Domain<'T1 * 'T2> =
        Properties.Domain(first, second, fun one two -> (one, two))

    member _.MergeSources3(first: Domain<'T1>, second: Domain<'T2>, third: Domain<'T3>) : Domain<'T1 * 'T2 * 'T3> =
        Properties.Domain(first, second, third, fun one two three -> (one, two, three))

    member _.MergeSources4
        (first: Domain<'T1>, second: Domain<'T2>, third: Domain<'T3>, fourth: Domain<'T4>)
        : Domain<'T1 * 'T2 * 'T3 * 'T4> =
        Properties.Domain(first, second, third, fourth, fun one two three four -> (one, two, three, four))

    member _.MergeSources5
        (first: Domain<'T1>, second: Domain<'T2>, third: Domain<'T3>, fourth: Domain<'T4>, fifth: Domain<'T5>)
        : Domain<'T1 * 'T2 * 'T3 * 'T4 * 'T5> =
        Properties.Domain(
            first,
            second,
            third,
            fourth,
            fifth,
            // The computation expression's and!: F# calls MergeSources5 with five sources, as many as are joined.
            // fsharplint:disable-next-line MaxNumberOfItemsInTuple
            fun one two three four five -> (one, two, three, four, five)
        )

    member _.MergeSources6
        (
            first: Domain<'T1>,
            second: Domain<'T2>,
            third: Domain<'T3>,
            fourth: Domain<'T4>,
            fifth: Domain<'T5>,
            sixth: Domain<'T6>
        ) : Domain<'T1 * 'T2 * 'T3 * 'T4 * 'T5 * 'T6> =
        Properties.Domain(
            first,
            second,
            third,
            fourth,
            fifth,
            sixth,
            // The computation expression's and!: F# calls MergeSources6 with six sources, as many as are joined.
            // fsharplint:disable-next-line MaxNumberOfItemsInTuple
            fun one two three four five six -> (one, two, three, four, five, six)
        )
