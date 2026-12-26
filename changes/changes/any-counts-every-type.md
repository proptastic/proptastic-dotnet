- **`Any<T>()` counts a level each time a draw comes back into any type it's inside.** A ring of
  types, as `record Folder(Files? Files)` and `record Files(Folder? Folder)` are, was a level deeper
  only on coming back to the type the draw began with, so a folder's files nested up to nine deep,
  and a bigger ring nested deeper with each type it held. Now, as in Rust, Swift and F#, coming back
  into a record or sum type the draw is inside is a level deeper whichever it is, so a folder's files
  end six deep; a record drawn as its sum type's case isn't counted again. What a seed draws
  changes for a type that reaches itself through another, from where a draw first comes back into
  the second type; a type that holds only itself, as `Tree` does, draws as before.
