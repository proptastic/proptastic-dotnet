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
/// The alphabets <c>Domain.from</c> takes, as C#'s <c>Properties</c> has them:
/// <c>strings () |> Domain.from [ Alphabets.uppercase; Alphabets.digits ]</c>.
/// </summary>
[<RequireQualifiedAccess>]
module Alphabets =
    // Each literal is a word of the vocabulary, Alphabets.digits in every edition, cased as F#
    // cases a value.
    // fsharplint:disable LiteralNames
    /// <summary>0 to 9.</summary>
    [<Literal>]
    let digits = Properties.Digits

    /// <summary>0 to 9, a to f and A to F.</summary>
    [<Literal>]
    let hexDigits = Properties.HexDigits

    /// <summary>a to z.</summary>
    [<Literal>]
    let lowercase = Properties.Lowercase

    /// <summary>A to Z.</summary>
    [<Literal>]
    let uppercase = Properties.Uppercase

    /// <summary>a to z and A to Z.</summary>
    [<Literal>]
    let letters = Properties.Letters

    /// <summary>Letters and digits.</summary>
    [<Literal>]
    let alphanumeric = Properties.Alphanumeric

    /// <summary>The printable ASCII characters, the space among them.</summary>
    [<Literal>]
    let printableAscii = Properties.PrintableAscii

    /// <summary>The space, tab, and line and page breaks.</summary>
    [<Literal>]
    let whitespace = Properties.Whitespace
