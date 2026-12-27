- **Each `!` and `#pragma warning disable` in `src` says why.** The repository's own analyzers,
  `src/Proptastic.Shape`, fail the build on a null-forgiving `!` (PTR001) or a pragma (PTR002)
  with no comment saying why. Of the 216 `!` in `src`, 33 are left, each with its reason; the
  rest are proved by a pattern, a guard or a nullable attribute.
