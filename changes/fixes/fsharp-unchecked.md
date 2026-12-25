- **F#'s PT0013 warns of the F# package's own properties.** The build step read a test's return
  type as a property only in the core's namespace, so `[<Fact>] let sorts () = forAll (integers ())`,
  which returns `Proptastic.FSharp.Property`, built without a word and passed without a try. It
  now knows the F# package's `Property` and `StatefulProperty` too.
