- **Numbers are written the same under Mono as on .NET 10.** Unity's Mono writes a `double` with
  `"R"` in other digits, and throws reading one past `double.MaxValue`, so a seed's model JSON,
  a share's digits and a printed bound came out otherwise in a Unity test. proptastic now works
  each number's shortest round-trip digits out itself, exactly, and reads one too large as
  infinity, so every runtime writes what .NET 10 writes.
