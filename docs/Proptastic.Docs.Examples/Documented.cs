// A declaration of the library's that its documentation file comments on, and the examples in that
// comment: what an `<example>`'s `<code>` shows, as the compiler wrote it out.
using System.Xml.Linq;

namespace Proptastic.Docs.Examples;

/// <summary>
/// A commented declaration: its documentation ID, <c>M:Proptastic.Property`1.Check(…)</c>, the name
/// it spells, <c>Check</c>, the type it's declared in, and the code of each of its examples.
/// </summary>
public sealed record Documented(string Id, string Name, string Type, IReadOnlyList<string> Examples)
{
    /// <summary>Every declaration a documentation file comments on, in its order.</summary>
    public static IReadOnlyList<Documented> Read(XDocument file) =>
        [.. file.Descendants("member").Select(member => Of((string?)member.Attribute("name") ?? "", member))];

    /// <summary>
    /// The declaration <paramref name="id"/> names: a type's, <c>T:Proptastic.Domain`1</c>, or a
    /// member's, <c>M:Proptastic.Properties.ForAll``1(Proptastic.Domain{``0})</c>.
    /// </summary>
    public static Documented Of(string id, XElement comment)
    {
        var path = id[(id.IndexOf(':', StringComparison.Ordinal) + 1)..];
        var bare = path.Split('(')[0];
        var dot = bare.LastIndexOf('.');
        var type = id.StartsWith("T:", StringComparison.Ordinal) ? bare : bare[..Math.Max(dot, 0)];
        var name = bare[(dot + 1)..].Split('`')[0];
        return new(id, name, type, [.. comment.Elements("example").Elements("code").Where(Runs).Select(code => Code(code.Value))]);
    }

    /// <summary>
    /// Whether a <c>&lt;code&gt;</c> is C# to run: one with no <c>language</c>, or <c>csharp</c>;
    /// <c>&lt;code language="text"&gt;</c> is output, or a sketch, and isn't run.
    /// </summary>
    public static bool Runs(XElement code) =>
        (string?)code.Attribute("language") is null or "csharp" or "cs";

    /// <summary>
    /// An example's code as a reader would write it: its blank first and last lines gone and its
    /// lines moved left as far as they all go.
    /// </summary>
    public static string Code(string text)
    {
        var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n')
            .Select(line => line.TrimEnd()).SkipWhile(line => line.Length == 0).Reverse()
            .SkipWhile(line => line.Length == 0).Reverse().ToList();
        var indent = lines.Where(line => line.Length > 0)
            .Select(line => line.Length - line.TrimStart().Length).DefaultIfEmpty(0).Min();
        return string.Join('\n', lines.Select(line => line.Length == 0 ? line : line[indent..]));
    }
}
