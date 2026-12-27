- **A pin of a collection compiles in Unity.** Unity compiles a project's tests as C# 9, which has
  no collection expression, so `.Example([100])` didn't compile there. On .NET Standard 2.1, the
  build Unity uses, a pin now writes an array as `new int[] { 1, 2 }`, a byte string as
  `new byte[] { 0xCA, 0xFE }`, and another collection as an initializer of its own type,
  `new List<int> { 100 }`, or `new List<int>()` for none. A collection of a type C# 9 can't make
  that way, such as a `ReadOnlyCollection<int>`, pins by its seed. The counterexample line, and
  .NET 10's pins, are as they were.
