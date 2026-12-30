using System;
using System.Text;
using System.Text.RegularExpressions;
using Proptastic.Running;

namespace Proptastic.Report;

/// <summary>
/// Colour where a person reads a terminal, and nothing for anyone else (decision 22). proptastic
/// writes its lines plain, then paints the shapes it knows: colour is only ever added, so stripping
/// it gives back the plain text, byte for byte. The palette and its roles are mutastic's: green
/// for what passed, red only on the word that says something failed, amber for a warning, cyan for
/// what to copy, bold for the test's name and the input, dim for labels.
/// </summary>
/// <remarks>
/// <c>PROPTASTIC_COLOR</c> chooses: <c>always</c>, <c>never</c>, or <c>auto</c>, the default. Auto
/// colours when <c>NO_COLOR</c> isn't set, <c>TERM</c> isn't <c>dumb</c>, and no agent or mutant
/// run is reading, and either <c>FORCE_COLOR</c> asks for it or the test's own stdout is a
/// terminal. <c>dotnet test</c> pipes a test's output and writes it into its reports, where colour
/// would show as escape codes, so auto leaves it plain (C#'s <c>colour</c> binding, E5).
/// </remarks>
internal static partial class Colour
{
    /// <summary>What passed or is done.</summary>
    internal const string Green = "32";

    /// <summary>What failed: only the word that says so.</summary>
    internal const string Red = "1;31";

    /// <summary>A warning, or what needs a look.</summary>
    internal const string Amber = "33";

    /// <summary>What to copy: a pin line, a rerun command, a seed, a version.</summary>
    internal const string Cyan = "36";

    /// <summary>The test's name, the input, a model's name.</summary>
    internal const string Bold = "1";

    /// <summary>A label, or what's said by the way.</summary>
    internal const string Dim = "2";

    /// <summary>Whether proptastic's lines are painted, as <c>PROPTASTIC_COLOR</c> and the place say.</summary>
    internal static bool On() => On(Settings.Said, terminal: !Console.IsOutputRedirected);

    /// <summary><see cref="On()"/>, with what each variable says and whether stdout is a terminal given.</summary>
    internal static bool On(Func<string, string?> said, bool terminal)
    {
        switch (said(Setting.Color.Variable)?.Trim().ToLowerInvariant() ?? "auto")
        {
            case "always":
                return true;
            case "never":
                return false;
        }
        if (PlainForReaders(said))
        {
            return false;
        }
        if (said("FORCE_COLOR") is { } force)
        {
            return force != "0" && !force.Equals("false", StringComparison.OrdinalIgnoreCase);
        }
        return terminal;
    }

    /// <summary>Whether whoever reads the text needs it plain: an agent or mutastic, which parse it, or a person who said so with <c>NO_COLOR</c> or a terminal that can't show it.</summary>
    private static bool PlainForReaders(Func<string, string?> said) =>
        said(Setting.Agent.Variable) is "1" or "true" or "on"
        || said(Setting.Mutant.Variable) is not null
        || said("NO_COLOR") is not null
        || said("TERM") == "dumb";

    /// <summary><paramref name="text"/> without its colour: what a reader without it sees.</summary>
    internal static string Stripped(string text) => Escape().Replace(text, "");

    /// <summary><paramref name="text"/> painted when colour is <see cref="On()"/>, else as it is.</summary>
    internal static string Painted(string text) => On() ? Paint(text) : text;

    /// <summary><paramref name="text"/> with each shape proptastic prints painted.</summary>
    internal static string Paint(string text)
    {
        var lines = text.Split('\n');
        var painted = new StringBuilder();
        var key = "";
        for (var index = 0; index < lines.Length; index++)
        {
            painted.Append(index > 0 ? "\n" : "");
            var line = lines[index];
            if (Shapes.Fact().Match(line) is { Success: true } fact)
            {
                key = fact.Groups["key"].Value;
                painted.Append(fact.Groups["indent"].Value).Append(Code(Dim, key + ":")).Append(Value(key, fact.Groups["value"].Value));
            }
            else if (key.Length > 0 && line.StartsWith("    ", StringComparison.Ordinal))
            {
                painted.Append(Value(key, line)); // a stacked value, under its key
            }
            else
            {
                key = "";
                painted.Append(Shapes.Line(line));
            }
        }
        return painted.ToString();
    }

    /// <summary>A fact's value, as its key says: the input bold, what to copy cyan, a comment dim.</summary>
    private static string Value(string key, string value) =>
        string.IsNullOrWhiteSpace(value) ? value
        : key switch
        {
            "pin it" or "replay" or "rerun" or "saved" => OutsideComment(value, Cyan),
            "shrunk steps" => Shapes.Step(value),
            _ => OutsideComment(value, Bold),
        };

    /// <summary><paramref name="value"/> painted after its indent and up to a trailing <c>// …</c>, dimmed.</summary>
    private static string OutsideComment(string value, string code)
    {
        var shown = value.TrimStart();
        var indent = value[..(value.Length - shown.Length)];
        if (shown.StartsWith("// ", StringComparison.Ordinal))
        {
            return indent + Code(Dim, shown); // a stacked comment, a line its own
        }
        return Shapes.Comment().Match(shown) is { Success: true } comment
            ? indent + Code(code, comment.Groups["value"].Value) + Code(Dim, comment.Groups["comment"].Value)
            : indent + Code(code, shown);
    }

    /// <summary><paramref name="text"/> in <paramref name="sgr"/>, then the colour reset; nothing to paint stays nothing.</summary>
    internal static string Code(string sgr, string text) => text.Length == 0 ? text : $"\u001b[{sgr}m{text}\u001b[0m";

    /// <summary>The line <paramref name="match"/> matched, each named group painted with the code after it; the text between them kept as it is.</summary>
    internal static string Painted(Match match, params string[] groupsAndCodes)
    {
        var painted = new StringBuilder();
        var line = match.Value;
        var at = 0;
        for (var index = 0; index < groupsAndCodes.Length; index += 2)
        {
            var group = match.Groups[groupsAndCodes[index]];
            if (group.Success)
            {
                painted.Append(line, at, group.Index - match.Index - at).Append(Code(groupsAndCodes[index + 1], group.Value));
                at = group.Index - match.Index + group.Length;
            }
        }
        return painted.Append(line, at, line.Length - at).ToString();
    }

    [GeneratedRegex("\u001b\\[[0-9;]*m")]
    private static partial Regex Escape();
}
