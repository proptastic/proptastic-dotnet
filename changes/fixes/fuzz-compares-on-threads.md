- **`proptastic fuzz` searches code that compares on threads of its own.** What a guided search
  keeps of each input's comparisons could be written by two threads at once, and then run past its
  table: the code under test threw an `IndexOutOfRangeException` it never threw, a false
  counterexample said to be flaky, or the search itself ended with an `ArgumentOutOfRangeException`.
  Each comparison now claims its places at once, and the search reads only what the table holds.
