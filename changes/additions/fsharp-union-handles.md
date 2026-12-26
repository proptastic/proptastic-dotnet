- **F#'s steps as a union hold handles.** A case holds a `Handle`, drawn by
  `Domain.ofHandles accounts` as a step's argument draws one, and its step takes the value it
  names, `accounts[account]`, as C#'s typed steps take `[Handle("account")]`. A failure shows
  `var account1 = Open` then `Deposit (account1, 1)`, and pins
  `Deposit (Handle("account", 1), 1L)`; a step whose handle isn't live is skipped. A step by name
  names a union's case too, `Step("Deposit", Handle("account", 1), 1L)`, and a run that mixes
  the two pins every step by name, as an F# list holds one kind.
