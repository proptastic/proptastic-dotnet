- **An F# test's model starts in its project's folder.** A model run as a command, and its path,
  were found from the test project's folder only where that held a `.csproj`, so an F# test's
  ran in the folder the tests were built to, and `command "dotnet" [ "models/leap/LeapYear.dll" ]`
  found nothing. A folder with an `.fsproj` is a project's too.
