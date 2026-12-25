- **An event's fields are in Java's order.** A failure's event put `shrunk`, `flaky`, the
  counterexample, the assertion and the rendered failure before its `id`, and a pass's put
  `incomplete` and `targets` before its statistics. Each is now in the order Java's are written in,
  so a person or a tool comparing two editions' events reads them field for field.
