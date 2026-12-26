using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Proptastic.Modelling;

namespace Proptastic.Specs;

/// <summary>
/// A spec's state graph, as TLC dumps it with <c>-dump dot,actionlabels</c> (decision 34): each
/// state and its variables, the initial ones filled, and each edge, its action named by the
/// <c>last</c> its target keeps, <c>&lt;&lt;"Reserve", A&gt;&gt;</c>.
/// </summary>
internal sealed partial class Graph
{
    /// <summary>Each state by the id TLC gave it.</summary>
    internal Dictionary<string, Dictionary<string, Tla>> States { get; } = [];

    /// <summary>The states the spec starts from, in the graph's order.</summary>
    internal List<string> Initial { get; } = [];

    /// <summary>For a state and an action, the states the action reaches, in the graph's order.</summary>
    internal Dictionary<(string From, string Action), List<string>> Next { get; } = [];

    /// <summary>The spec's actions, in the order the graph first takes them.</summary>
    internal List<string> Actions { get; } = [];

    /// <summary>How many edges it has.</summary>
    internal int Edges { get; private set; }

    /// <summary>Spec <paramref name="name"/>'s graph from <paramref name="file"/>; it throws a <see cref="ModelFailure"/> where it can't be followed.</summary>
    internal static Graph Read(string name, string file)
    {
        if (!File.Exists(file))
        {
            throw new ModelFailure($"proptastic: couldn't read spec {name}'s graph {file}: run TLC with -dump dot,actionlabels");
        }
        return Of(name, File.ReadAllText(file));
    }

    /// <summary>Spec <paramref name="name"/>'s graph from TLC's <paramref name="text"/>; it throws where a state's value can't be read, or there's no <c>last</c>.</summary>
    internal static Graph Of(string name, string text)
    {
        var graph = new Graph();
        var edges = new List<Match>();
        foreach (var line in text.Split('\n').Select(line => line.TrimEnd('\r')))
        {
            if (EdgeLine().Match(line) is { Success: true } edge)
            {
                edges.Add(edge);
            }
            else if (NodeLine().Match(line) is { Success: true } node)
            {
                graph.Add(node, name);
            }
        }
        graph.CheckLast(name);
        foreach (var edge in edges)
        {
            graph.Add(edge.Groups["from"].Value, edge.Groups["to"].Value, edge.Groups["label"].Value);
        }
        return graph;
    }

    /// <summary>Throws where a state of spec <paramref name="name"/> has no <c>last</c>, the step each edge is.</summary>
    private void CheckLast(string name)
    {
        if (States.Values.Any(state => !state.ContainsKey("last")))
        {
            throw new ModelFailure(
                $"proptastic: spec {name}'s graph has no `last` history variable, which says which step each edge is: dump it from the module "
                + "Models.Build() writes, which adds it, or a step the code silently drops would pass, as every spec allows a step that changes nothing");
        }
    }

    private void Add(Match node, string name)
    {
        var id = node.Groups["id"].Value;
        try
        {
            States[id] = State(Unescaped(node.Groups["label"].Value));
        }
        catch (NotTla unread)
        {
            throw new ModelFailure($"proptastic: spec {name}'s graph: {unread.Message}");
        }
        if (node.Groups["rest"].Value.Contains("filled", StringComparison.Ordinal) && !Initial.Contains(id))
        {
            Initial.Add(id);
        }
    }

    /// <summary>An edge, its action named by the <c>last</c> it reaches: a module proptastic wrote labels every edge with the relation's own name.</summary>
    private void Add(string from, string to, string label)
    {
        var action = States.GetValueOrDefault(to)?.GetValueOrDefault("last") is Tla.Seq { Items: [Tla.Text recorded, ..] } ? recorded.Value : label;
        var reached = Next.TryGetValue((from, action), out var known) ? known : Next[(from, action)] = [];
        if (!reached.Contains(to))
        {
            reached.Add(to);
        }
        if (!Actions.Contains(action))
        {
            Actions.Add(action);
        }
        Edges++;
    }

    /// <summary>The variables the graph's states have, <c>last</c> among them, by name.</summary>
    internal IReadOnlyList<string> Variables => States.Values.FirstOrDefault()?.Keys.Order(StringComparer.Ordinal).ToList() ?? [];

    /// <summary>TLC's escapes in a label undone: <c>\\</c>, <c>\n</c> and <c>\"</c>.</summary>
    internal static string Unescaped(string label)
    {
        var said = new StringBuilder();
        var escaping = false;
        foreach (var character in label)
        {
            if (escaping)
            {
                said.Append(character == 'n' ? '\n' : character);
                escaping = false;
            }
            else if (character == '\\')
            {
                escaping = true;
            }
            else
            {
                said.Append(character);
            }
        }
        return escaping ? said.Append('\\').ToString() : said.ToString();
    }

    /// <summary><c>/\ position = 80\n/\ status = (A :&gt; "new")</c>: each variable, its value read.</summary>
    internal static Dictionary<string, Tla> State(string label)
    {
        var state = new Dictionary<string, Tla>();
        foreach (var part in label.Split("\n/\\ "))
        {
            var line = part.StartsWith("/\\ ", StringComparison.Ordinal) ? part[3..] : part;
            var equals = line.IndexOf(" = ", StringComparison.Ordinal);
            if (equals <= 0 || !line[..equals].All(Tla.InWord))
            {
                continue;
            }
            state[line[..equals]] = TlaReader.Read(line[(equals + 3)..]);
        }
        return state;
    }

    /// <summary><c>-5167631918536747601 -&gt; 1045069758526690793 [label="FollowedNext",…];</c>: an edge, its states and the label TLC gave its action.</summary>
    [GeneratedRegex("^(?<from>-?[0-9]+) -> (?<to>-?[0-9]+) \\[label=\"(?<label>[\\p{L}\\p{N}_]+)\"")]
    private static partial Regex EdgeLine();

    /// <summary><c>5019211211640029179 [label="/\\ i = 0",style = filled]</c>: a state's id, its label as written, and the rest, which says whether it's filled.</summary>
    [GeneratedRegex("^(?<id>-?[0-9]+) \\[label=\"(?<label>(?:[^\"\\\\]|\\\\.)*)\"(?<rest>.*)$")]
    private static partial Regex NodeLine();
}
