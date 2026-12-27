// The docs' own marks, which a page and the README leave out of the code they show: a test's
// FailsOnPurpose("…") or NeedsTlc beside its Fact, in C#'s attribute list or F#'s. Beside it, a
// mark takes no line of its own, so a file written from the snippets, as a reader types it, has
// the reader's lines.
using System.Text.RegularExpressions;

namespace Proptastic.Docs.Support;

/// <summary>Code as a page shows it: without the docs' marks.</summary>
internal static partial class Marks
{
    [GeneratedRegex(@"(?<separator>, |; )(?<mark>FailsOnPurpose\(""[^""\n]*""\)|NeedsTlc)(?<end>\]|>\])")]
    private static partial Regex Beside();

    /// <summary><paramref name="code"/> without the marks beside a test's own attributes: <c>[Fact]</c> for <c>[Fact, FailsOnPurpose("…")]</c>.</summary>
    internal static string Stripped(string code) => Beside().Replace(code, match => match.Groups["end"].Value);
}
