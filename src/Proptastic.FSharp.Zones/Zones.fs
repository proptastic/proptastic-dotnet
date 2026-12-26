namespace Proptastic.FSharp

open NodaTime
open Proptastic

/// <summary>
/// Region zones in F#, from the package <c>Proptastic.FSharp.Zones</c>: <c>zones ()</c>, opened
/// with <c>Proptastic.FSharp</c>, and <c>Domain.inZones</c> beside the other refinements.
/// </summary>
[<AutoOpen>]
module Zones =

    /// <summary>
    /// Region zones from a list of thirteen, UTC first, so a counterexample shrinks toward UTC;
    /// their rules are NodaTime's bundled copy of the tz database. In
    /// <c>dateTimes () |> Domain.inZones (zones ())</c>, a zone's transitions are edges, and a
    /// failure names the database's version.
    /// </summary>
    let zones () : RegionZones = Regions.Zones()

/// <summary>Refining date-times into zones, qualified as the other refinements are: <c>Domain.inZones</c>.</summary>
[<CompilationRepresentation(CompilationRepresentationFlags.ModuleSuffix)>]
module Domain =

    /// <summary>
    /// Each date-time placed in a zone drawn from <paramref name="zones"/>, after it, a NodaTime
    /// <c>ZonedDateTime</c>: <c>dateTimes () |> Domain.inZones (zones ())</c>, whose transitions
    /// are edges. A wall time the zone skips moves later by the gap; one it repeats takes the
    /// earlier offset. Provisional: how a skipped or repeated wall time is drawn may change in a
    /// minor release.
    /// </summary>
    let inZones (zones: Domain<DateTimeZone>) (dateTimes: DateTimes) : ZonedDateTimes = dateTimes.InZones(zones)
