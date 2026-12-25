- **A value's own `ToString` shows a line feed as `\n`.** What can't be seen in it was already
  escaped, but a line feed, tab or carriage return as `\u000a`, `\u0009` or `\u000d`, where a
  string's text and every other edition use the contract's short escapes. It's now `\n`, `\t` and
  `\r`, in a stateful test's state too.
