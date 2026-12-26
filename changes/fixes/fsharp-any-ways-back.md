- **F#'s `any` cuts a union short where C#'s `Any<T>()` does.** It counted each union it drew
  inside another as a level deeper, so a union another holds, as a term holds its type, was cut to
  its cases that end a draw a level or more sooner, and drew other values than C# and the other
  editions from the same choices. It now counts the ways back into a type being drawn, as they do.
