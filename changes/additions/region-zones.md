- **Region zones, in the new package `Proptastic.Zones`.** `Zones()` draws a NodaTime
  `DateTimeZone` from the contract's thirteen, UTC first, and `DateTimes().InZones(Zones())` a
  `ZonedDateTime`, a zone's transitions among its edges (decision 91). The package depends on
  NodaTime 3.3.7, pinned exactly, whose bundled tz database (2026f) every zone's rules come from,
  never the system's. A failure that drew a region zone names that version in a `tzdb` fact and
  its counterexample file's `tzdb=` line, and a replay under another version says so on a `!`
  line. `InZones` is provisional.
