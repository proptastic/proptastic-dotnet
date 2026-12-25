- **A guided search tries a signed byte's value in a byte.** Code that compared a byte as an
  `sbyte` with -54 kept -54, which a byte's domain refused, so a guided search never tried 0xCA
  there and never got past it. A compared number now goes into an integer's draw read at the
  type's width as well, signed or unsigned, so -54 is a byte's 0xCA and 0xCA an `sbyte`'s -54, as
  the Rust edition reads it.
