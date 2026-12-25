- **proptastic builds for .NET Standard 2.1, the profile Unity compiles against.** The package
  carries the library and Proptastic.Sync for `netstandard2.1` beside `net10.0`, with the same
  words, and the same seeds draw, shrink and print the same, held by a transcript both builds
  pass. On .NET Standard 2.1, `Dates()` and `Times()` draw a `DateTime` and a `TimeSpan`, as
  there's no `DateOnly` or `TimeOnly`, and `Integers<T>()` takes any `struct`, refusing one it
  can't draw when the property runs. Zones and the build step's switch points aren't there yet.
