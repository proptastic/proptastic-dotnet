// How long drawing took differs from run to run, and a `slow` warning says so: so where only its
// figure differs, a capture keeps the figure of the run that wrote it, and a capture that has no
// such warning isn't given one by a run on a busy machine.
using System.Text.RegularExpressions;

namespace Proptastic.Docs.Support;

/// <summary>The seconds a <c>slow</c> warning says drawing took, which no two runs agree on.</summary>
internal static partial class Seconds
{
    /// <summary>
    /// <paramref name="kept"/> where it differs from <paramref name="now"/> only in the seconds a
    /// <c>slow</c> warning took, so a page keeps the figure of the run that wrote it; else
    /// <paramref name="now"/>. Where there's a <paramref name="kept"/> with no <c>slow</c> warning, a
    /// warning in <paramref name="now"/> is left out, so a busy machine can't give a page one.
    /// </summary>
    internal static string Kept(string kept, string now)
    {
        var shown = kept.Length == 0 || Warning().IsMatch(kept) ? now : Warning().Replace(now, "");
        return Masked(kept) == Masked(shown) ? kept : shown;
    }

    /// <summary><paramref name="text"/> with each figure of seconds a <c>slow</c> warning gives shown as <c>…</c>.</summary>
    private static string Masked(string text) => Taken().Replace(text, "${before}…${after}");

    /// <summary>The figure of seconds in a <c>slow</c> warning, and what's around it.</summary>
    [GeneratedRegex(@"(?<before> values took )(?<figure>[0-9][0-9,.]*)(?<after> s, not counting the checks)")]
    private static partial Regex Taken();

    /// <summary>A <c>slow</c> warning: its header line, then its indented lines.</summary>
    [GeneratedRegex(@"^(?<header>proptastic: [^\n]* drew slowly \(seed 0x[0-9a-f]+\)\n)(?<lines>(?:  [^\n]*\n)*)", RegexOptions.Multiline)]
    private static partial Regex Warning();
}
