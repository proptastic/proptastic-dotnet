// A reader's file as a page has them type it: the snippets the page shows, joined as it joins them,
// written to a project of the docs' own. A failure captured from there names the lines the reader's
// file has, which a snippet's own file, with its markers and the rest, can't.
using Xunit;

namespace Proptastic.Docs.Support;

/// <summary>A reader's file, as a page has them type it, made from the snippets it shows.</summary>
internal static class Typed
{
    /// <summary>The snippets named, joined as a page joins them: a blank line between, a line feed at the end.</summary>
    internal static string Joined(params string[] names)
    {
        var snippets = Snippets.All();
        return string.Join("\n", names.Select(name => snippets[name])).TrimEnd('\n') + "\n";
    }

    /// <summary>
    /// <paramref name="file"/> with the snippet <paramref name="part"/> where the snippet
    /// <paramref name="replaced"/> was, each indented by <paramref name="indent"/>, as a page has a
    /// reader change one part of their file.
    /// </summary>
    internal static string Replaced(string file, string replaced, string part, string indent)
    {
        var snippets = Snippets.All();
        var before = Indented(snippets[replaced], indent);
        Assert.True(file.Contains(before, StringComparison.Ordinal), $"the file as typed has no {replaced} for {part} to replace");
        return file.Replace(before, Indented(snippets[part], indent), StringComparison.Ordinal);
    }

    /// <summary>
    /// Holds <paramref name="file"/>, in the docs' project <paramref name="project"/>, to
    /// <paramref name="text"/>; or writes it, when the docs are being written, and builds the
    /// project again, so a capture taken from it next runs what it says.
    /// </summary>
    internal static void Hold(string project, string file, string text)
    {
        var path = Path.Combine(DocsFolder.Root, project, file);
        if (DocsFolder.Read(path) == text)
        {
            return;
        }
        DocsFolder.Hold(path, text, $"{project}/{file}");
        Child.Build(project);
    }

    private static string Indented(string text, string indent) =>
        string.Join('\n', text.Split('\n').Select(line => line.Length == 0 ? line : indent + line));
}
