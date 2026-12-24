namespace Proptastic;

/// <summary>
/// What a span holds: one kind of draw, named as the contract's <c>counterexamples.spans</c> names
/// it (decision 108).
/// </summary>
internal enum Label
{
    /// <summary>The property's draw: every value its check is handed.</summary>
    Draw,
    /// <summary>A list, from its first choice to the flag that ends it.</summary>
    List,
    /// <summary>A set, as a list.</summary>
    Set,
    /// <summary>A map, as a list of entries.</summary>
    Map,
    /// <summary>A string, as a list of characters.</summary>
    String,
    /// <summary>A byte string, as a list of bytes, or one of its edges.</summary>
    Bytes,
    /// <summary>One element of a list, a set, a string or a byte string: its flag, if any, and its value.</summary>
    Element,
    /// <summary>One entry of a map: its flag, if any, its key and its value.</summary>
    Entry,
    /// <summary>A value made from several draws: its fields.</summary>
    Record,
    /// <summary>One field of a record.</summary>
    Field,
    /// <summary>A pick of <c>OneOf</c> and its value.</summary>
    Variant,
    /// <summary>An optional value: its flag and the value, if any.</summary>
    Optional,
    /// <summary>A stateful test's steps, from the first flag to the one that ends them.</summary>
    Steps,
    /// <summary>One step: its flag, its pick and its arguments.</summary>
    Step,
    /// <summary>A step's arguments.</summary>
    Argument,
    /// <summary>A filter: every value it drew.</summary>
    Filter,
    /// <summary>One value a filter drew, kept or not.</summary>
    Attempt,
    /// <summary>A recursive value, or a branch of one: all it draws, its own branches among it.</summary>
    Branch,
}

/// <summary>Labels as the contract writes them.</summary>
internal static class Labels
{
    /// <summary>The label as the contract's span trees write it: <c>element</c>.</summary>
    internal static string Text(this Label label) => label.ToString().ToLowerInvariant();
}
