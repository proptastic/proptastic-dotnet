- **The internet module: `IpAddresses()`, `Domains()`, `Emails()` and `Urls()`.** Static on the
  new class `Internet` in the library itself, as they need no package: `using static
  Proptastic.Internet;` (decision 94). `IpAddresses()` draws `IPAddress`es, version 4 first, its
  edges the contract's, shrinking to `0.0.0.0` and pinned as `IPAddress.Parse("0.0.0.0")`.
  `Domains()` draws RFC 1123 host names, `Emails()` addresses both RFC 5322's dot-atom and HTML
  accept, and `Urls()` `https` and `http` URLs a WHATWG parser leaves as they are, each a `string`
  shrinking to `a.com`, `a@a.com` or `https://a.com/`; `Domains(topLevel)`, `Emails(hosts)` and
  `Urls(hosts)` take the test's own. The same choices draw what Java's edition draws. Every word
  is provisional. Where a namespace named `Domains` is in scope, C# finds it before the word:
  `Internet.Domains()` always works.
