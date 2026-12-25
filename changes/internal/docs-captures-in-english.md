- **The docs' captures run `dotnet test` in English.** A capture finds the failure by `dotnet
  test`'s own lines, which the .NET CLI translates, so every capture failed on a machine set to
  German or Japanese. The child now runs with `DOTNET_CLI_UI_LANGUAGE=en`, whatever it inherits.
