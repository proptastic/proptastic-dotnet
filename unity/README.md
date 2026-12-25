# proptastic in Unity

`io.proptastic` is the Unity package: proptastic's .NET Standard 2.1 build and the step builder.
`tests` is a Unity project whose tests hold the package to the library's own:

- `ConformanceTests`: each of the contract's scenarios, as `tests/Proptastic.ConformanceTests` runs
  them.
- `TranscriptTests`: the transcript both .NET builds write
  (`tests/Proptastic.Tests/Builds/transcript.txt`): the same draws, shrinks, failures, events,
  manifest and model JSON, byte for byte.
- `StepBuilderTests`: a `[StepBuilder]` class, its steps written by the generator under Unity's
  C# 9.
- `ThreadsTests`: steps on threads finding a lost update and a deadlock in `Assets/Races`, the
  code under test the tests reference, in the editor, and refusing in a player.
- `PropertyTests`: what differs, dates as `DateTime` and the refusal of a type `Integers<T>()`
  can't draw.

The same tests run in the editor, on Mono, as EditMode tests, and in a Windows player built with
IL2CPP, as a shipped game is.

## Running them

```sh
just unity-test "/mnt/c/Program Files/Unity/Hub/Editor/6000.7.1f1/Editor/Unity.exe"
just unity-player "/mnt/c/Program Files/Unity/Hub/Editor/6000.7.1f1/Editor/Unity.exe"
```

Each builds the package's assemblies, copies `unity/` to a folder Unity will open, runs the editor
in batch mode and leaves the results in `unity/tests/results`. Unity refuses a project on a
case-sensitive file system, as WSL's is, so from WSL the copy goes to the Windows user's temporary
folder; elsewhere, name a folder as the second argument. The player needs Unity's Windows IL2CPP
module and Visual Studio's C++ tools.

Batch mode needs a Unity licence activated on the machine. The scripts never sign in.

## Running them in CI

Unity's licence is what CI lacks: no job runs these yet. A job could:

1. Run on a Linux runner in a container with the editor, such as GameCI's `unityci/editor` images
   for the version in `tests/ProjectSettings/ProjectVersion.txt`, with the `linux-il2cpp` module
   for the player.
2. Activate a licence from repository secrets, `UNITY_LICENSE` (a Personal licence's `.ulf`) or
   `UNITY_EMAIL`, `UNITY_PASSWORD` and `UNITY_SERIAL` for a Plus or Pro seat, with
   `game-ci/unity-test-runner`, which runs `-runTests` as `scripts/unity.sh` does.
3. Run `scripts/unity.sh package` first, so the package holds this commit's assemblies, then the
   EditMode tests and the player's, on `StandaloneLinux64` there.
4. Keep `unity/tests/results` as the job's artifact.

Setting up the licence and its secrets is the repository owner's.
