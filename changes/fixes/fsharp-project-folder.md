- **An F# test project's folder is the one its `.fsproj` is in.** proptastic looked only for a
  `.csproj`, so in an F# project a model command's relative path started in the build's output
  folder and the corpus went there too, or beside a `.csproj` further up. It now finds a `.fsproj`
  or a `.vbproj` as it finds a `.csproj`, so `command "dotnet" [ "models/leap/LeapYear.dll" ]`
  and `.proptastic/corpus` are from the F# project's own folder.
