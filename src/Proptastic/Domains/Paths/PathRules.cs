namespace Proptastic;

/// <summary>
/// A profile's rules, as the contract's <c>paths.profiles</c> has them (decision 120): the
/// separator its paths are joined with, the other one, which it draws inside a name, the hostile
/// names it draws, simplest first, and its edges, the paths that broke real tools.
/// </summary>
/// <param name="Separator">What its paths are joined with.</param>
/// <param name="Other">The separator it doesn't join with, which it draws inside a name.</param>
/// <param name="Hazards">The hostile names it draws, the first the simplest.</param>
/// <param name="Edges">Its edges, each a path its plain draw reaches.</param>
internal sealed record PathRules(string Separator, string Other, Hazard[] Hazards, string[] Edges)
{
    /// <summary>POSIX's rules: case and ignorable code points for macOS, whose file systems are POSIX's.</summary>
    private static readonly PathRules Posix = new(
        "/",
        "\\",
        [Hazard.DotDot, Hazard.GitCase, Hazard.GitIgnorable, Hazard.Normalization, Hazard.Separators, Hazard.Long],
        ["..", "../../etc/passwd", ".Git/config", ".GIT/config", ".g\u200Cit/config", "\uFEFF.git/config", "cafe\u0301"]);

    /// <summary>Windows's rules: case, short names, devices and trailing dots and spaces, for NTFS.</summary>
    private static readonly PathRules Windows = new(
        "\\",
        "/",
        [Hazard.DotDot, Hazard.GitCase, Hazard.GitShort, Hazard.Device, Hazard.Trailing, Hazard.Normalization, Hazard.Separators, Hazard.Long],
        [
            "..", "..\\..\\windows\\win.ini", ".Git\\config", "git~1\\config", "GIT~1\\config", ".git.\\config",
            ".git \\config", "CON", "con.txt", "NUL", "COM1", "LPT1.txt",
        ]);

    /// <summary>Every hostile name either system has, joined as POSIX joins them.</summary>
    private static readonly PathRules Portable = new(
        "/",
        "\\",
        [
            Hazard.DotDot, Hazard.GitCase, Hazard.GitIgnorable, Hazard.GitShort, Hazard.Device, Hazard.Trailing,
            Hazard.Normalization, Hazard.Separators, Hazard.Long,
        ],
        ["..", "../../etc/passwd", ".Git/config", ".g\u200Cit/config", "git~1/config", ".git./config", "CON", "aux.txt", "COM1", "cafe\u0301"]);

    /// <summary>The rules of <paramref name="profile"/>.</summary>
    internal static PathRules Of(PathProfile profile) => profile switch
    {
        PathProfile.Posix => Posix,
        PathProfile.Windows => Windows,
        _ => Portable,
    };
}
