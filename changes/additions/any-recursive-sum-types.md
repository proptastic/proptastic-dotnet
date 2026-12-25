- **`Any<T>()` draws an abstract record that holds itself**, `record Sum(Expr Left, Expr Right) :
  Expr`: past four levels it picks only the records that end a draw, as Java's does for a sealed
  type, so every draw ends. One whose every record holds it again is refused, saying so.
