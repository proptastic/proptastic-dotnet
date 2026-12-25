- **`Any<T>()` refuses a record whose `required` members its constructor leaves unset.** A record
  written with `required` properties and no positional constructor, as save data often is, was
  drawn as `new T()` every try, each property its default, so a property over it passed without
  testing anything, and `With` on one of its properties said the record didn't hold it. It's now
  refused, naming the members, and saying to draw it with `Domain`.
