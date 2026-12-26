- **A failure's event says a step as it was drawn.** A step as a value spelled its form for an
  event only when the event read it, after the steps had run, so a step that changed its own value,
  a class with a setter, showed it changed. Only a value that can't change, an F# union or record,
  a C# record of init-only members, a string or a number, is spelled late now; any other is
  spelled as it's drawn.
