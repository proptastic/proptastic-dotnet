- **A Unity package, `io.proptastic`, in `unity/`.** It holds the .NET Standard 2.1 build and the
  step builder, labelled as a Roslyn analyzer. A Unity project in `unity/tests` runs the
  conformance scenarios, the step builder and the transcript both .NET builds write, in the
  editor on Mono and in a Windows player built with IL2CPP: `just unity-test` and
  `just unity-player` (unity/README.md). A Unity project, which has no `.csproj`, is found by its
  `ProjectSettings/ProjectVersion.txt`, so a failure's `↳` line and location and the corpus work
  there, and the test's line is looked for only below proptastic's own frames, as an IL2CPP
  stack goes on past where proptastic caught the failure.
