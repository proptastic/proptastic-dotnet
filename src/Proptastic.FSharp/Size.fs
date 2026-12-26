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
/// One end of a size or a length, inclusive or not, as <c>Domain.ofSize</c> and
/// <c>Domain.ofLength</c> take it, alone or in a pair: <c>Domain.ofSize (AtLeast 1, AtMost 50)</c>.
/// </summary>
type Size =
    /// <summary>At least this many.</summary>
    | AtLeast of int
    /// <summary>At most this many.</summary>
    | AtMost of int
    /// <summary>More than this many.</summary>
    | GreaterThan of int
    /// <summary>Fewer than this many.</summary>
    | LessThan of int

    member internal this.Bound =
        match this with
        | AtLeast count -> Properties.AtLeast count
        | AtMost count -> Properties.AtMost count
        | GreaterThan count -> Properties.GreaterThan count
        | LessThan count -> Properties.LessThan count
