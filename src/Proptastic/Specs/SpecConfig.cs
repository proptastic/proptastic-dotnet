using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Proptastic.Specs;

/// <summary>A spec's files beside where its graph goes: its module and each it extends there, and which version of the spec they are (decision 37).</summary>
internal sealed record SpecFiles(string Name, string Directory)
{
    /// <summary>The module <c>&lt;name&gt;.tla</c>.</summary>
    internal string Module => Path.Combine(Directory, Name + ".tla");

    /// <summary>The config <c>&lt;name&gt;.cfg</c>.</summary>
    internal string Config => Path.Combine(Directory, Name + ".cfg");

    /// <summary>The spec's module and, depth first, each module it extends that's here.</summary>
    internal List<string> Modules()
    {
        var found = new List<string>();
        Extended(Name, found);
        return found;
    }

    private void Extended(string name, List<string> found)
    {
        var module = Path.Combine(Directory, name + ".tla");
        if (found.Contains(module) || !File.Exists(module))
        {
            return;
        }
        found.Add(module);
        var extends = File.ReadAllText(module).Split('\n').FirstOrDefault(line => line.StartsWith("EXTENDS", StringComparison.Ordinal));
        if (extends is null || extends.Length <= "EXTENDS".Length || !char.IsWhiteSpace(extends["EXTENDS".Length]))
        {
            return;
        }
        foreach (var other in Words.Of(extends["EXTENDS".Length..]))
        {
            Extended(other, found);
        }
    }

    /// <summary>
    /// The spec's version (decision 37): a <c>\* version: X</c> comment line in its module, else
    /// <c>sha256:</c> over that module, the modules here it extends and its config; with no module
    /// here, <c>graph sha256:</c> over the graph <paramref name="graph"/>.
    /// </summary>
    internal string Version(string graph)
    {
        if (!File.Exists(Module))
        {
            return "graph " + Modelling.LakeVersion.Hash(Directory, [graph]);
        }
        foreach (var line in File.ReadAllText(Module).Split('\n').Where(line => line.StartsWith("\\* version: ", StringComparison.Ordinal)))
        {
            var given = line["\\* version: ".Length..].TrimEnd();
            if (given.Length > 0 && !given.Any(char.IsWhiteSpace))
            {
                return given;
            }
        }
        return Modelling.LakeVersion.Hash(Directory, [.. Modules(), .. File.Exists(Config) ? [Config] : Array.Empty<string>()]);
    }
}

/// <summary>The words of TLA+ text: runs of letters, digits and <c>_</c>.</summary>
internal static class Words
{
    internal static List<string> Of(string text) => [.. Spans(text).Select(span => text[span])];

    /// <summary>Where each word of <paramref name="text"/> is.</summary>
    internal static List<Range> Spans(string text)
    {
        var spans = new List<Range>();
        for (var at = 0; at < text.Length; at++)
        {
            if (!Tla.InWord(text[at]))
            {
                continue;
            }
            var start = at;
            while (at < text.Length && Tla.InWord(text[at]))
            {
                at++;
            }
            spans.Add(start..at);
        }
        return spans;
    }
}

/// <summary>A constant the config sets, and its value as written, on one line.</summary>
internal sealed record Assigned(string Name, string Value)
{
    /// <summary><c>Limit = 100</c> or <c>Orders = {A, B, C}</c> in a config's constants: each name and its value, the last of a name given twice kept, where it was last given.</summary>
    internal static List<Assigned> All(string constants)
    {
        var found = new List<Assigned>();
        var rest = constants;
        while (rest.IndexOf('=', StringComparison.Ordinal) is var equals and >= 0)
        {
            var before = rest[..equals].TrimEnd();
            var name = new string([.. before.Reverse().TakeWhile(Tla.InWord).Reverse()]);
            var after = rest[(equals + 1)..].TrimStart();
            var value = Given(after);
            if (name.Length > 0 && value.Length > 0)
            {
                found.RemoveAll(known => known.Name == name);
                found.Add(new Assigned(name, string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))));
            }
            rest = after[value.Length..];
        }
        return found;
    }

    /// <summary>The value at the start of <paramref name="after"/>: <c>{…}</c> to its closing brace, or up to a space or a brace.</summary>
    private static string Given(string after)
    {
        if (!after.StartsWith('{'))
        {
            return new string([.. after.TakeWhile(character => !char.IsWhiteSpace(character) && character is not '{' and not '}')]);
        }
        var close = after.IndexOf('}', StringComparison.Ordinal);
        return close < 0 ? after : after[..(close + 1)];
    }
}

/// <summary>
/// What a spec's config and modules beside where its graph goes declare, as TLC would check it:
/// the config's constants as written, their values, the model values they name and its
/// invariants, and the modules' text without comments. Only what's declared is read, so it holds
/// for any spec. All empty when the config or the module isn't there.
/// </summary>
internal sealed class SpecConfig
{
    private static readonly HashSet<string> Keywords =
    [
        "CONSTANTS", "CONSTANT", "INIT", "NEXT", "SPECIFICATION", "INVARIANTS", "INVARIANT", "PROPERTY", "PROPERTIES", "CONSTRAINTS", "CONSTRAINT",
        "ACTION_CONSTRAINTS", "ACTION_CONSTRAINT", "SYMMETRY", "VIEW", "ALIAS", "CHECK_DEADLOCK", "POSTCONDITION",
    ];

    internal SpecConfig(SpecFiles files)
    {
        Name = files.Name;
        Directory = files.Directory;
        var modules = files.Modules();
        if (!File.Exists(files.Config) || modules.Count == 0)
        {
            return;
        }
        Config = File.ReadAllText(files.Config);
        Sources = string.Concat(modules.Select(module => Uncommented(File.ReadAllText(module)) + "\n"));
    }

    internal string Name { get; }

    internal string Directory { get; }

    /// <summary>The config, as written.</summary>
    internal string Config { get; } = "";

    /// <summary>The modules' text, without comments.</summary>
    internal string Sources { get; } = "";

    /// <summary>The config's constants as written, after <c>CONSTANTS</c>.</summary>
    internal string Constants => Section("CONSTANT");

    /// <summary>The invariants the config names.</summary>
    internal List<string> Invariants => Words.Of(Section("INVARIANT"));

    /// <summary>Each constant the config sets, and its value as written, on one line.</summary>
    internal List<Assigned> Values => Assigned.All(Constants);

    /// <summary>The model values the constants declare: names in their values that aren't constants.</summary>
    internal List<string> ModelValues
    {
        get
        {
            var assigned = Values;
            var constants = assigned.Select(one => one.Name).ToHashSet();
            return [.. assigned.SelectMany(one => Words.Of(one.Value)).Where(word => char.IsLetter(word[0]) && !constants.Contains(word) && word is not "TRUE" and not "FALSE").Distinct()];
        }
    }

    /// <summary>The variables the modules declare, in the order they do: the names after each <c>VARIABLE</c> or <c>VARIABLES</c>, joined by commas.</summary>
    internal List<string> Variables
    {
        get
        {
            var spans = Words.Spans(Sources);
            var found = new List<string>();
            for (var place = 0; place < spans.Count; place++)
            {
                if (Sources[spans[place]] is "VARIABLE" or "VARIABLES")
                {
                    found.AddRange(Listed(spans, place).Where(name => !found.Contains(name)));
                }
            }
            return found;
        }
    }

    /// <summary>The config's lines that give its constants and model values to a module of proptastic's.</summary>
    internal string ConstantsConfig
    {
        get
        {
            var config = new StringBuilder();
            if (Constants.Trim().Length > 0)
            {
                config.Append("CONSTANTS").Append(Constants).Append('\n');
            }
            if (ModelValues is { Count: > 0 } models)
            {
                config.Append("CONSTANTS\n").Append(string.Concat(models.Select(model => $"    {model} = {model}\n")));
            }
            return config.ToString();
        }
    }

    /// <summary>The text of every section <paramref name="keyword"/>, or its plural, starts, joined.</summary>
    private string Section(string keyword)
    {
        var text = Uncommented(Config);
        var starts = Words.Spans(text).Where(span => Keywords.Contains(text[span])).ToList();
        var said = new StringBuilder();
        for (var place = 0; place < starts.Count; place++)
        {
            var word = text[starts[place]];
            if ((word is "CONSTANTS" or "INVARIANTS" ? word[..^1] : word) == keyword)
            {
                var end = place + 1 < starts.Count ? starts[place + 1].Start : text.Length;
                said.Append(text[starts[place].End..end]);
            }
        }
        return said.ToString();
    }

    /// <summary>The names a declaration lists, <c>a, b, c</c>, from the word at <paramref name="keyword"/>, the declaration's keyword.</summary>
    private List<string> Listed(List<Range> spans, int keyword)
    {
        var found = new List<string>();
        for (var place = keyword + 1; place < spans.Count; place++)
        {
            var between = Sources[spans[place - 1].End..spans[place].Start].Trim();
            if (between != (found.Count == 0 ? "" : ","))
            {
                break;
            }
            found.Add(Sources[spans[place]]);
        }
        return found;
    }

    /// <summary><paramref name="source"/> without its comments: each <c>(* … *)</c> a space, each <c>\* …</c> to the line's end nothing.</summary>
    internal static string Uncommented(string source)
    {
        var said = new StringBuilder();
        var rest = source;
        while (FirstComment(rest) is var comment and >= 0)
        {
            said.Append(rest[..comment]);
            var after = rest[(comment + 2)..];
            if (rest[comment] == '(')
            {
                said.Append(' ');
                var close = after.IndexOf("*)", StringComparison.Ordinal);
                rest = close < 0 ? "" : after[(close + 2)..];
            }
            else
            {
                var end = after.IndexOf('\n', StringComparison.Ordinal);
                rest = end < 0 ? "" : after[end..];
            }
        }
        return said.Append(rest).ToString();
    }

    private static int FirstComment(string text)
    {
        var block = text.IndexOf("(*", StringComparison.Ordinal);
        var line = text.IndexOf("\\*", StringComparison.Ordinal);
        return block < 0 ? line : line < 0 ? block : Math.Min(block, line);
    }
}
