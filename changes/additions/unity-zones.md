- **Zones in Unity.** An optional Unity package, `io.proptastic.zones`, beside `io.proptastic`,
  holds Zones built for .NET Standard 2.1 and NodaTime, so `Zones()` and
  `DateTimes().InZones(…)` draw and shrink in Unity's editor and in an IL2CPP player as on .NET 10.
  It's apart so a project that doesn't want NodaTime doesn't get it.
