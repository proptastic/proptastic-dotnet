namespace Proptastic;

// Path text.
public static partial class Properties
{
    /// <summary>
    /// Path text that must be safe on every system, <see cref="PathProfile.Portable"/>'s: see
    /// <see cref="Paths(PathProfile)"/>. A counterexample shrinks toward <c>"a"</c>. Provisional.
    /// </summary>
    /// <returns>The paths.</returns>
    /// <example>
    /// <code>
    /// ForAll(Paths())
    ///     .Check(path => Assert.Equal(path, string.Join('/', path.Split('/'))));
    /// </code>
    /// </example>
    public static Paths Paths() => Paths(PathProfile.Portable);

    /// <summary>
    /// Path text under <paramref name="profile"/>'s rules, <c>Paths(PathProfile.Windows)</c>: one
    /// to five names joined by its separator, each an ordinary name or, one in four, a hostile one,
    /// such as <c>..</c>, <c>.Git</c>, <c>git~1</c>, <c>CON.txt</c>, <c>a.</c> or a name past 255
    /// characters; one try in 8, a path that broke a real tool, such as <c>.Git/config</c>. A
    /// <see cref="string"/>, never a <c>FileInfo</c>. A counterexample shrinks toward <c>"a"</c>.
    /// Provisional: which system's rules count is contested, so a minor release may change what it
    /// draws.
    /// </summary>
    /// <param name="profile">Whose rules the paths are drawn under.</param>
    /// <returns>The paths.</returns>
    public static Paths Paths(PathProfile profile) => new(profile);
}
