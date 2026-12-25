- **An xUnit v3 test under VSTest prints a rerun line VSTest takes.** xUnit's adapter starts an
  xUnit v3 test app as its own process, so it was taken for the testing platform's, and its rerun
  line gave `dotnet test` `--filter-method`, which VSTest refuses as an unknown switch. The app
  started by the adapter is now known by its runner's arguments, and the line filters by
  `FullyQualifiedName`.
