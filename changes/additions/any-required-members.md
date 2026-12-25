- **`Any<T>()` draws a record's `required` members.** Each property or field marked `required` that
  its constructor doesn't take is drawn as its type says, as a positional property is, a base
  record's too, set through its `init` or `set`, given a domain of its own by `With`, and shrunk
  and printed with the rest. A pin writes them in an object initializer,
  `.Example(new Save { Name = "", Level = 0 })`, and F#'s as named arguments,
  `new Save(Name = "", Level = 0)`. A constructor marked `[SetsRequiredMembers]` is taken at its
  word: it's called as any other, and the members it sets are left as it sets them. Code built for
  .NET Standard 2.1, as Unity's is, is read the same.
