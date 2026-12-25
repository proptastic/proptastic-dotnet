- **Region zones, in the new package `Proptastic.Zones`.** `Zones()` draws a NodaTime
  `DateTimeZone` from the contract's thirteen, UTC first, and `DateTimes().InZones(Zones())` a
  `ZonedDateTime`, a zone's transitions among its edges (decision 91). The package depends on
  NodaTime 3.3.7 or later, whose bundled tz database (2026f in 3.3.7) every zone's rules come from,
  never the system's, so a project can take a newer tz database without waiting for a release; a
  newer one may change what a seed draws in a region zone. A failure that drew a region zone names
  that version in a `tzdb` fact and its counterexample file's `tzdb=` line, and a replay under
  another version says so on a `!` line. `InZones` is provisional.
