- **Steps as an F# union draw as fast as typed steps.** Each step drawn was spelled for a failure
  as it was drawn, by F#'s reflection, asked again for every value, and by the union's own
  `ToString`: drawing a property's first 100 tries took five times as long as its C# twin's, and
  on a busy machine went over a second, so a pass printed a `slow` warning. F#'s reflection is
  asked once for each type, and a step's form for an event is spelled only when an event shows it.
