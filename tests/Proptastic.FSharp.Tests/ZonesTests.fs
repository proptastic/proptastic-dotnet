/// Region zones in F#: the words of Proptastic.FSharp.Zones, beside F#'s own.
module Proptastic.FSharp.Tests.ZonesTests

open NodaTime
open Proptastic.FSharp
open Xunit

[<Fact>]
let ``zones are the tz database's own`` () =
    forAll (zones ())
    |> tries 20
    |> check (fun zone -> Assert.Same(zone, DateTimeZoneProviders.Tzdb[zone.Id]))

[<Fact>]
let ``date-times placed in zones are refined as F# refines`` () =
    forAll (dateTimes () |> Domain.inZones (zones ()))
    |> tries 20
    |> check (fun zoned -> Assert.Equal(zoned, zoned.ToInstant().InZone(zoned.Zone)))

[<Fact>]
let ``inZones sits beside the core's refinements`` () =
    forAll (
        dateTimes ()
        |> Domain.inZones (zones () |> Domain.filter (fun zone -> zone.Id <> "UTC"))
    )
    |> tries 20
    |> check (fun zoned -> Assert.NotEqual<string>("UTC", zoned.Zone.Id))

[<Fact>]
let ``a zone pins as F# writes it`` () =
    let report =
        Failures.report (fun () ->
            forAll (dateTimes () |> Domain.inZones (zones ()))
            |> seed 1UL
            |> check (fun zoned -> zoned.Zone.Id = "never"))

    Assert.Contains(
        "|> example (new ZonedDateTime(new LocalDateTime(2001, 1, 1, 0, 0, 0), DateTimeZoneProviders.Tzdb[\"UTC\"], Offset.Zero))",
        report
    )

    // the pin as printed compiles in F#
    forAll (dateTimes () |> Domain.inZones (zones ()))
    |> tries 1
    |> example (
        // Written as the pin line above writes it, which is what this test shows.
        // fsharplint:disable-next-line RedundantNewKeyword
        new ZonedDateTime(new LocalDateTime(2001, 1, 1, 0, 0, 0), DateTimeZoneProviders.Tzdb["UTC"], Offset.Zero)
    )
    |> check (fun zoned -> zoned.Zone.Id = "UTC" || zoned.Zone.Id <> "UTC")
