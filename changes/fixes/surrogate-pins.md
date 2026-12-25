- **A pin keeps a lone surrogate in an IL2CPP player.** IL2CPP keeps a string literal as UTF-8,
  where a lone surrogate is U+FFFD, so `.Example("\ud800")` replayed another string and could pass.
  On .NET Standard 2.1 a pin now builds each run of lone surrogates as the program runs,
  `.Example("a" + new string(new[] { (char)0xD800 }) + "b")`; the counterexample line is unchanged.
