- **A regex refusal names no type of proptastic's.** `Strings().Matching(…)` refused a lookaround,
  a back reference or a flag as `Proptastic.Pattern+Refusal`, a type of its own. It's now an
  `ArgumentException`, as every other refusal is, and the message is unchanged.
