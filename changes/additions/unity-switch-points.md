- **Steps on threads in Unity's editor.** The Unity package's post-processor,
  `Unity.Proptastic.CodeGen`, gives what the editor compiles switch points, as the build step does
  after `dotnet build`: each test assembly that references proptastic, and the project's
  assemblies those tests reference, which the package's editor script lists. So a lost update or a
  deadlock in plain code is found there as on .NET 10. `PROPTASTIC_NO_SWITCH_POINTS` keeps an
  assembly as compiled, and where the list can't yet be read, `PROPTASTIC_SWITCH_POINTS` asks for
  them. A player's code is never rewritten, and steps on threads say so.
