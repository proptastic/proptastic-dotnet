namespace Proptastic;

/// <summary>
/// Whose rules <c>Paths(…)</c> draws under (decision 120): the separator a path is joined with,
/// and which hostile names it draws. Provisional, as which system's rules count is contested, so a
/// minor release may change what it draws (decision 83).
/// </summary>
public enum PathProfile
{
    /// <summary>
    /// POSIX's: joined with <c>/</c>, a backslash an ordinary character; <c>..</c>, <c>.git</c> in
    /// other cases and with code points macOS's HFS+ ignores, NFC and NFD, a backslash inside a
    /// name, and names past 255 characters.
    /// </summary>
    Posix,

    /// <summary>
    /// Windows's: joined with <c>\</c>, a <c>/</c> a separator too; <c>..</c>, <c>.git</c> in other
    /// cases, its 8.3 short name <c>git~1</c>, device names such as <c>CON</c> and
    /// <c>COM1.txt</c>, trailing dots and spaces, NFC and NFD, a <c>/</c> inside a name, and names
    /// past 255 characters.
    /// </summary>
    Windows,

    /// <summary>
    /// Every system's: joined with <c>/</c>, drawing each hostile name either of the others draws,
    /// for text that must be safe wherever it ends up. What <c>Paths()</c> draws.
    /// </summary>
    Portable,
}
