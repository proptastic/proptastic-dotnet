- **F# has every refinement and argument form C# has.** `Domain.inBase64`, `Domain.urlSafe`,
  `Domain.unpadded`, `Domain.inHex`, `Domain.nonCanonical` and `Domain.inSerials` pipe as the
  rest do; `domains`, `emails` and `urls` take the test's own hosts, `emails (elements
  [ "example.com" ])`, and `paths` a profile, `paths PathProfile.Posix`, as C#'s overloads do.
  `Domain.excluding` keeps integers and dates what they were, so a bound can follow it, and on
  dates takes days of the week or what leaves a date out, `Domain.excluding (fun day -> day.Day
  = 13)`.
