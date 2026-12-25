using System;

namespace Proptastic.Running;

/// <summary>
/// A check that returned false, as F#'s <c>check (fun xs -> … = …)</c> can: a failure with no
/// message of its own, and no frame of the test's, as the check had returned when it was found.
/// So it says where the check is, the <paramref name="File"/> and <paramref name="Line"/> its
/// caller is at, for the failure's <c>↳</c> line; and, where the language can tell, by
/// <paramref name="Returned"/>, the expression whose value it returned and that one's line, read
/// only when the failure is reported.
/// </summary>
internal sealed class ReturnedFalse(string File, int Line, Func<(string Expression, int Line)?>? Returned = null)
    : Exception("the check returned false")
{
    internal string File { get; } = File;

    internal int Line { get; } = Line;

    /// <summary>The expression the check returned false from, and its line, where it can be read.</summary>
    internal (string Expression, int Line)? Expression() => Returned?.Invoke();
}
