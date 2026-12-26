- **Proptastic.Zones is mutation tested each night.** `just mutate` runs Stryker.NET 5.2.0 on
  `Proptastic.Zones` against the library's tests, on the Microsoft Testing Platform, into
  `artifacts/mutation`; the nightly mutation workflow runs it and keeps the report. No score fails
  it yet. Its first run found tests missing for a transition's edges at a range's ends, for the
  null guards and for a fixed zone west of Greenwich, which now have them.
