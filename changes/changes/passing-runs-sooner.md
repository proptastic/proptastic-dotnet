- **A property no longer slows down as its project grows.** Each one read every other property's
  line in `properties.json` again before it wrote its own. In a project of 300 properties, 100 tries
  of an integer take 3 ms in place of 14. A pass also finds sooner that its draws have too many
  values for `.Exhaustively()`. The same seed draws the same values.
