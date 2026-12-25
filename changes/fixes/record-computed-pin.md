- **A record with a computed property pins by its constructor.** A positional record such as
  `record Trade(int Quantity, int Price) { public long Total => … }` had no pin line, as its
  computed property isn't one its constructor takes. The pin is now `new Trade(3, 0)`; a record
  with a property its constructor doesn't set, which the pin couldn't give back, still pins the
  seed.
