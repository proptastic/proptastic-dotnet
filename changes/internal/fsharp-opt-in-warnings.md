- **F#'s opt-in warnings fail the build.** The F# compiler leaves some of its warnings off unless
  asked for: a value nothing reads, a doc comment naming a parameter there isn't, the old index
  syntax and others. `Directory.Build.props` turns on those worth having, as errors, and says why
  each of the rest stays off. They found two of the reference's doc comments naming parameters
  that don't exist, and a parameter of the F# speller nothing read.
