- **The `↳` line shows F#'s statement whole.** F# places a failing call at a part of it, the right
  of a `||` or an argument on a line of its own, so the line showed `n > 1_000_000_000` for
  `Assert.True(n < 5 || n > 1_000_000_000)`; it now goes back to the statement's start. Type
  arguments with a comma, `Assert.Equal<Map<string, int>>(…)`, no longer end the statement there,
  in C# or F#; a statement over lines is joined with no space after an opening bracket or before a
  closing one, as Java's is, `Assert.True(x, y)` not `Assert.True( x, y )`; and a check returning
  false on one line with another lambda is read from `check`'s own.
