- **F#'s lock in a closure is named by its field.** `lock london (fun () -> lock newYork …)` took
  the inner lock in a closure F# made, so a deadlock named it `monitor of Object`; it now names it
  `monitor of Transfers.newYork`, by the field or captured local that holds it. And a `TimeSpan`
  pins in F# as C# writes it, `TimeSpan.FromSeconds(-1.0)` or `TimeSpan.FromMilliseconds(250.0)`
  where it's whole, not `TimeSpan.FromTicks(-10000000L)`.
