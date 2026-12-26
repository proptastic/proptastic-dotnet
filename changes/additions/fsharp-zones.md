- **Region zones in F#.** The package `Proptastic.FSharp.Zones` spells the `zones` module's words
  as F# spells the rest, `zones ()` and `Domain.inZones`:
  `forAll (dateTimes () |> Domain.inZones (zones ()))`. It holds them apart from
  `Proptastic.FSharp`, as `Proptastic.Zones` does C#'s, so only a project that asks for zones
  takes NodaTime.
