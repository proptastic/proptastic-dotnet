- **A Godot game's runs in the engine keep their files in the game's `bin/proptastic`.** Godot
  builds a game's C# to `.godot/mono/temp/bin`, so saved counterexamples, events and the manifest
  went to `.godot/mono/temp/bin/proptastic`, a cache the editor clears and where the CLI doesn't
  look. They now go to the game's own `bin/proptastic`, with a `.gdignore` so the editor doesn't
  import them.
