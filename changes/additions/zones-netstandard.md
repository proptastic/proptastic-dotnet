- **Zones build for .NET Standard 2.1 too.** Proptastic.Zones carries a `netstandard2.1` build
  beside `net10.0`'s, so `Zones()` and `DateTimes().InZones(…)` work where Unity compiles, with
  NodaTime's own .NET Standard build. Its tests run against that build as well.
