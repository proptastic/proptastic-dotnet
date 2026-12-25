namespace Proptastic.FSharp.Tests

open Proptastic
open Xunit

/// What a property that must fail printed.
module Failures =

    /// The report of the failure <paramref name="property"/> throws, in folders of its own, so
    /// it replays nothing an earlier property in the same test saved.
    let report (property: unit -> unit) =
        use _ = Own.start ()
        let failure = Assert.Throws<PropertyFailedException>(property)

        failure.Message

    /// The report's lines, the volatile ones (seed, tries, where it failed and what it saved) kept.
    let lines (report: string) = report.Split '\n' |> List.ofArray
