- **F# properties run in an IL2CPP player.** A player IL2CPP builds without file and line numbers
  names each stack frame's file `<00000000000000000000000000000000>`, and Proptastic.FSharp read
  it as a path, so every property there failed with "Illegal characters in path". It now reads
  such a frame as naming no file, as C#'s do.
