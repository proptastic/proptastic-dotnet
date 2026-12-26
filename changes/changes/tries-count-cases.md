- **Steps given as values count their cases in a stateful property's default tries.** A stateful
  property makes 500 tries for each step it can pick, and at least 1,000 (decision 185), but steps
  given as values counted as one step, so an F# union of four cases made 1,000 tries where C#'s
  four typed steps made 2,000. Their domain now counts its cases: `Any` of a sum type (an F# union,
  an abstract record's records, a nested one's included, or an enum) one for each, `Elements` the
  distinct cases among its values, `OneOf` what its parts count, and a name, filter, edges, form
  or `With` what the domain under it does; any other domain is one, and a step by name beside them
  adds one. What a seed draws is unchanged, `.Tries(n)`, `|> tries n`, `PROPTASTIC_TRIES` and the
  profiles still win, and a property on threads still makes 100.
