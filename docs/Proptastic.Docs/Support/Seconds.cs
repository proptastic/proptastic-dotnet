// How long a `slow` warning says drawing took differs from run to run, so where only that differs,
// a capture keeps the figure of the run that wrote it.
using System.Text.RegularExpressions;

namespace Proptastic.Docs.Support;

/// <summary>The seconds a <c>slow</c> warning says drawing took, which no two runs agree on.</summary>
internal static partial class Seconds
{
    /// <summary>
    /// <paramref name="kept"/> where it differs from <paramref name="now"/> only in the seconds a
    /// <c>slow</c> warning took, so a page keeps the figure of the run that wrote it; else
    /// <paramref name="now"/>.
    /// </summary>
    internal static string Kept(string kept, string now) => Masked(kept) == Masked(now) ? kept : now;

    /// <summary><paramref name="text"/> with each figure of seconds a <c>slow</c> warning gives shown as <c>…</c>.</summary>
    private static string Masked(string text) => Taken().Replace(text, "${before}…${after}");

    /// <summary>The figure of seconds in a <c>slow</c> warning, and what's around it.</summary>
    [GeneratedRegex(@"(?<before> values took )(?<figure>[0-9][0-9,.]*)(?<after> s, not counting the checks)")]
    private static partial Regex Taken();
}
