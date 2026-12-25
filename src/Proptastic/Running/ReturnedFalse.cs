using System;

namespace Proptastic.Running;

/// <summary>
/// A check that returned false, as F#'s <c>check (fun xs -> … = …)</c> can: a failure with no
/// message of its own, and no frame of the test's, as the check had returned when it was found.
/// So it says where the check is, the <paramref name="File"/> and <paramref name="Line"/> its
/// caller is at, for the failure's <c>↳</c> line.
/// </summary>
internal sealed class ReturnedFalse(string File, int Line) : Exception("the check returned false")
{
    internal string File { get; } = File;

    internal int Line { get; } = Line;
}
