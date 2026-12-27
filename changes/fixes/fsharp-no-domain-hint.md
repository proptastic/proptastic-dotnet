- **F#'s "no domain for" refusal names F#'s words.** It said
  `oneOf (Any<…>()) … its records, or for another, Domain(source => …)`, half C#. It now says
  `oneOf [ any<…> (); … ] its records, or for another, Domain.ofSource (fun source -> …)`, as F#
  calls them, and `OneOf(…) needs at least one domain` reads `oneOf [ … ]` too.
