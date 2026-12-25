using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Proptastic.Specs;

/// <summary>
/// The invariants a spec's config names, checked on a state the code reached that the spec
/// doesn't allow, so a failure says which it keeps and which it breaks (decision 34):
/// <c>keeps   invariants Within, Accounted</c>, or <c>breaks  invariant Within: position &lt;=
/// Limit, with position = 110, Limit = 100</c>. TLC evaluates them, run on a module that extends
/// the spec, its only initial state the code's, with the config's constants and model values as
/// the spec was checked.
/// </summary>
internal sealed class Invariants(SpecConfig config, Tlc? tlc, bool mutant)
{
    /// <summary>The most a shown definition takes; a longer one shows only the values it names.</summary>
    private const int Shown = 60;

    /// <summary>How long TLC has to say.</summary>
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(60);

    internal SpecConfig Config => config;

    /// <summary>The TLC that checks them; none where <c>PROPTASTIC_TLC</c> isn't set.</summary>
    internal Tlc? Tlc => tlc;

    /// <summary>Whether it's a mutant's run, which checks none.</summary>
    internal bool Mutant => mutant;

    private List<string> Names => config.Invariants;

    /// <summary>
    /// The lines saying which invariants <paramref name="state"/> keeps and breaks, given every
    /// variable the spec's graph has and the step's <c>last</c> as TLA+; none when the config names
    /// none, or in a mutant's run.
    /// </summary>
    internal List<string> Said(IReadOnlyDictionary<string, Tla> state, IReadOnlyList<string> variables, string last)
    {
        if (Names.Count == 0 || mutant)
        {
            return [];
        }
        try
        {
            return Evaluated(Initial(state, variables, last), state);
        }
        catch (NotTla untold)
        {
            return Unchecked(untold.Message);
        }
    }

    /// <summary>Each variable TLC's initial state sets, and its value in TLA+: the state's, and the step's <c>last</c> when the spec declares it; or why TLC can't be given the state.</summary>
    internal List<Assigned> Initial(IReadOnlyDictionary<string, Tla> state, IReadOnlyList<string> variables, string last)
    {
        var declaresLast = config.Variables.Contains("last");
        var models = config.ModelValues;
        var initial = new List<Assigned>();
        var missing = new List<string>();
        foreach (var variable in variables.Where(variable => variable != "last" || declaresLast))
        {
            if (state.TryGetValue(variable, out var value))
            {
                initial.Add(new Assigned(variable, value.Written(models)));
            }
            else if (variable == "last")
            {
                initial.Add(new Assigned(variable, last));
            }
            else
            {
                missing.Add(variable);
            }
        }
        return missing.Count == 0 ? initial : throw new NotTla($"the steps don't name {string.Join(", ", missing)}, which TLC needs");
    }

    private List<string> Evaluated(List<Assigned> initial, IReadOnlyDictionary<string, Tla> state)
    {
        if (tlc is null)
        {
            return Unchecked("set PROPTASTIC_TLC to TLC's tla2tools.jar");
        }
        var module = config.Name + "Holds";
        try
        {
            var output = tlc.Run(module, [new Tlc.Written(module, Module(module, initial))], config.ConstantsConfig + "INIT HoldsInit\nNEXT HoldsNext\n", (config.Directory, Limit));
            return Kept(Printed(output), state);
        }
        catch (TlcFailure untold)
        {
            return Unchecked("TLC said " + untold.Message);
        }
    }

    /// <summary><c>  invariants Within, Accounted not checked: &lt;why&gt;</c>.</summary>
    private List<string> Unchecked(string why) => [$"  invariants {string.Join(", ", Names)} not checked: {why}"];

    /// <summary><c>breaks  invariant Within: …</c> for each broken, then <c>keeps   invariants …</c>.</summary>
    internal List<string> Kept(IReadOnlyDictionary<string, bool> holds, IReadOnlyDictionary<string, Tla> state)
    {
        var lines = new List<string>();
        var kept = new List<string>();
        foreach (var invariant in Names)
        {
            if (holds.GetValueOrDefault(invariant))
            {
                kept.Add(invariant);
            }
            else
            {
                lines.Add($"  breaks  invariant {invariant}{Explained(invariant, state)}");
            }
        }
        if (kept.Count > 0)
        {
            lines.Add($"  keeps   {(kept.Count == 1 ? "invariant" : "invariants")} {string.Join(", ", kept)}");
        }
        return lines;
    }

    /// <summary><c>: position &lt;= Limit, with position = 110, Limit = 100</c>: the invariant's definition, if it's short, and the value of each variable and constant it names.</summary>
    private string Explained(string invariant, IReadOnlyDictionary<string, Tla> state)
    {
        if (Definition(config.Sources, invariant) is not { } body)
        {
            return "";
        }
        var values = config.Values;
        var named = new List<Assigned>();
        foreach (var word in Words.Of(Unquoted(body)).Where(word => named.All(known => known.Name != word)))
        {
            if (state.TryGetValue(word, out var value))
            {
                named.Add(new Assigned(word, value.Plainly));
            }
            else if (values.FirstOrDefault(one => one.Name == word) is { } constant)
            {
                named.Add(constant);
            }
        }
        var parts = new List<string>(body.Length <= Shown ? [body] : []);
        if (named.Count > 0)
        {
            parts.Add("with " + string.Join(", ", named.Select(one => $"{one.Name} = {one.Value}")));
        }
        return parts.Count == 0 ? "" : ": " + string.Join(", ", parts);
    }

    /// <summary>The module: the spec extended, its initial state the code's, printing each invariant.</summary>
    internal string Module(string module, IReadOnlyList<Assigned> initial)
    {
        var models = config.ModelValues;
        var text = new StringBuilder($"---- MODULE {module} ----\n\\* Written by proptastic: spec {config.Name}'s invariants, on the state the code reached.\n");
        text.Append(CultureInfo.InvariantCulture, $"EXTENDS {config.Name}, TLC\n\n");
        if (models.Count > 0)
        {
            text.Append(CultureInfo.InvariantCulture, $"CONSTANTS {string.Join(", ", models)}\n\n");
        }
        text.Append("HoldsInit ==\n");
        foreach (var one in initial)
        {
            text.Append(CultureInfo.InvariantCulture, $"  /\\ {one.Name} = {one.Value}\n");
        }
        foreach (var invariant in Names)
        {
            text.Append(CultureInfo.InvariantCulture, $"  /\\ PrintT(<<\"{invariant}\", {invariant}>>)\n");
        }
        return text.Append(CultureInfo.InvariantCulture, $"\nHoldsNext == UNCHANGED <<{string.Join(", ", initial.Select(one => one.Name))}>>\n====\n").ToString();
    }

    /// <summary>Each invariant's value, as TLC printed it, <c>&lt;&lt;"Within", TRUE&gt;&gt;</c>; refused with TLC's error when one is missing.</summary>
    internal Dictionary<string, bool> Printed(string output)
    {
        var holds = new Dictionary<string, bool>();
        foreach (var line in output.Split('\n').Select(line => line.TrimEnd('\r')).Where(line => line.StartsWith("<<\"", StringComparison.Ordinal) && line.EndsWith(">>", StringComparison.Ordinal)))
        {
            var inside = line[3..^2];
            var split = inside.IndexOf("\", ", StringComparison.Ordinal);
            if (split >= 0 && inside[(split + 3)..] is "TRUE" or "FALSE")
            {
                holds[inside[..split]] = inside[(split + 3)..] == "TRUE";
            }
        }
        return Names.All(holds.ContainsKey) ? holds : throw new TlcFailure(Tlc.Error(output, "nothing of them"));
    }

    /// <summary><c>position &lt;= Limit</c>: the body of <c>operator ==</c> in <paramref name="sources"/>, on one line, its spaces collapsed; it goes on over the lines after it that are indented or blank.</summary>
    internal static string? Definition(string sources, string name)
    {
        var lines = sources.Split('\n');
        for (var at = 0; at < lines.Length; at++)
        {
            if (!lines[at].StartsWith(name, StringComparison.Ordinal) || !lines[at][name.Length..].TrimStart().StartsWith("==", StringComparison.Ordinal))
            {
                continue;
            }
            var more = lines.Skip(at + 1).TakeWhile(line => line.Length == 0 || char.IsWhiteSpace(line[0]));
            var body = string.Concat([lines[at][name.Length..].TrimStart()[2..], .. more]);
            return string.Join(' ', body.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        }
        return null;
    }

    /// <summary><paramref name="text"/> with each string in double quotes taken out, its escapes inside it.</summary>
    internal static string Unquoted(string text)
    {
        var said = new StringBuilder();
        var (quoted, escaped) = (false, false);
        foreach (var character in text)
        {
            if (!quoted)
            {
                quoted = character == '"';
                said.Append(quoted ? "" : character);
            }
            else if (escaped)
            {
                escaped = false;
            }
            else
            {
                escaped = character == '\\';
                quoted = character != '"';
            }
        }
        return said.ToString();
    }
}
