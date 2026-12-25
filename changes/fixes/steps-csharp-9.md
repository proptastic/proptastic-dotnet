- **The step builder's code compiles as C# 9.** It wrote a file-scoped namespace, which C# 10
  added, so a Unity project, compiling C# 9, couldn't build a `[StepBuilder]` class. It now
  writes a namespace with braces.
