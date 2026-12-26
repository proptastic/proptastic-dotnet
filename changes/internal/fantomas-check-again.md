- **`just lint` checks the F# format again.** Fantomas fell out of `just fmt` and `just lint` when
  the Unity package came, so five F# files drifted unchecked. Both run it again, over every
  folder, so a new F# project is formatted without being listed.
