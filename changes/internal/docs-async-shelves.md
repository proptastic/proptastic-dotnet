- **The C# async listings show the `Shelves` they call.** `Shelves.AStockedShelf()` was called
  with no `Shelves` in sight. Each listing that adds to it now shows it whole, as
  `public static partial class Shelves { … }`, so the first shows the class and `Amounts()`, and
  each copies and compiles on its own.
