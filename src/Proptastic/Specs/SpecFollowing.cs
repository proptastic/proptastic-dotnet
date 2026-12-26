using System;
using System.Collections.Generic;
using System.Linq;
using Proptastic.Json;
using Proptastic.Modelling;
using Proptastic.Report;
using Proptastic.Running;
using Proptastic.Stateful;

namespace Proptastic.Specs;

/// <summary>
/// A step as the spec names it: its action, <c>reserve</c> as <c>Reserve</c>, and its arguments as
/// plain values, none when one has no plain kind: then no step of the spec with arguments is this one.
/// </summary>
internal sealed class SpecStep
{
    internal SpecStep(string name, IReadOnlyList<object?> arguments)
    {
        Action = name.Length == 0 ? name : char.ToUpperInvariant(name[0]) + name[1..];
        Shown = [.. arguments.Select(argument => Report.Shown.Of(argument).Flat)];
        var plain = arguments.Select(TlaArguments.Plain).ToList();
        Plain = plain.All(argument => argument is not null) ? [.. plain.Select(argument => argument!)] : null;
    }

    internal string Action { get; }

    internal IReadOnlyList<Tla>? Plain { get; }

    /// <summary>The step's <c>last</c> as TLA+ data, <c>&lt;&lt;"Reserve", "A"&gt;&gt;</c>: an argument with no plain kind as a failure shows it, which TLC can't be given.</summary>
    internal Tla Last => new Specs.Tla.Seq([new Specs.Tla.Text(Action), .. Plain ?? [.. Shown.Select(shown => (Tla)new Specs.Tla.Other(shown))]]);

    /// <summary>Its arguments as a failure shows them.</summary>
    internal IReadOnlyList<string> Shown { get; }

    /// <summary>The step's <c>last</c> in TLA+, <c>&lt;&lt;"Reserve", A&gt;&gt;</c>: a string a model value of <paramref name="models"/> written bare; an argument with no plain kind as a failure shows it.</summary>
    internal string Tla(IReadOnlyList<string> models)
    {
        var parts = new List<string> { $"\"{Action}\"" };
        for (var place = 0; place < Shown.Count; place++)
        {
            parts.Add(Written(place, models) ?? Shown[place]);
        }
        return "<<" + string.Join(", ", parts) + ">>";
    }

    private string? Written(int place, IReadOnlyList<string> models)
    {
        try
        {
            return Plain?[place].Written(models);
        }
        catch (NotTla)
        {
            return null;
        }
    }

    /// <summary>Whether the spec's <c>last</c>, <c>&lt;&lt;"Reserve", A&gt;&gt;</c>, is this step's: its action, and each argument the spec's value of its own kind (the <c>tlaValues</c> binding, E30).</summary>
    internal bool IsLast(Tla? last) =>
        last is Specs.Tla.Seq { Items: [Specs.Tla.Text named, ..] } said && Plain is { } plain && named.Value == Action
        && said.Items.Count - 1 == plain.Count && said.Items.Skip(1).Zip(plain).All(pair => TlaArguments.IsArgument(pair.First, pair.Second));
}

/// <summary>One property's runs following a spec by its graph (decision 34): the spec, and what they reached of it.</summary>
internal sealed class SpecFollowing<TState> : ISpecRoute<TState>
{
    private readonly Spec<TState> spec;
    private readonly Graph graph;
    private readonly Invariants invariants;
    private readonly SpecActions actions;
    private readonly Dictionary<string, int> taken = [];
    private readonly HashSet<(string From, string To)> reached = [];
    private int runs;
    private int changed;
    private int left;

    /// <summary>What the run being played has done, counted once the run counts it.</summary>
    private Pending pending = new();

    /// <summary>The spec's states the run is at.</summary>
    private List<string> at = [];

    /// <summary>Whether the run has left the model.</summary>
    private bool outside;

    internal SpecFollowing(Spec<TState> spec, Graph graph, (string Version, Invariants Invariants) read, IReadOnlyList<Unreachable> unreachable)
    {
        this.spec = spec;
        this.graph = graph;
        invariants = read.Invariants;
        actions = new SpecActions(spec.Name, read.Version, graph.Actions, unreachable);
    }

    /// <summary><c>spec Reserve sha256:1a2b3c4d</c>: the spec, and which version of it was followed.</summary>
    private string Named => $"spec {spec.Name} {actions.Version}";

    /// <summary>What watches the steps for it.</summary>
    public Watching<TState> Watching => new(Started, Stepped);

    /// <summary>A run starting from <paramref name="state"/>: it must be one of the spec's initial states, unless it's outside the model.</summary>
    private void Started(TState state)
    {
        pending = new Pending();
        outside = !spec.Within(state);
        if (outside)
        {
            return;
        }
        var projected = Projected(state);
        at = Matching(graph.Initial, projected, null);
        if (at.Count == 0)
        {
            throw Failing($"the state steps start from, {Tla.Plain(projected)}, isn't one of spec {spec.Name}'s initial states");
        }
    }

    /// <summary>The step <paramref name="drawn"/>, the last of <paramref name="steps"/>, which reached <paramref name="state"/>: it must reach a state the spec's step for it reaches, or change nothing where the spec has no such step.</summary>
    private void Stepped(TState state, IReadOnlyList<Stateful.Said> steps, DrawnStep<TState> drawn)
    {
        if (outside || !spec.Within(state))
        {
            outside = true;
            pending.Left++;
            return;
        }
        var step = new SpecStep(drawn.Name, drawn.Arguments);
        var projected = Projected(state);
        var allowed = Allowed(step);
        var did = Matching(allowed, projected, step);
        if (did.Count > 0)
        {
            Took(step, did);
            return;
        }
        // The spec has no such step here, and the code did nothing.
        if (allowed.Count == 0 && Matching(at, projected, null).Count > 0)
        {
            return;
        }
        var detail = TlaWriting.Detail(Shown(allowed, projected), Shown(at, projected), projected);
        throw NotAllowed((steps.Count, drawn.Said), detail, projected, step);
    }

    private void Took(SpecStep step, List<string> did)
    {
        pending.Edges.AddRange(at.SelectMany(from => did.Select(to => (from, to))));
        at = did;
        pending.Taken.Add(step.Action);
        pending.Changed++;
    }

    private Dictionary<string, Tla> Projected(TState state)
    {
        try
        {
            return spec.Variables(state);
        }
        catch (NotTla unwritten)
        {
            throw Failing("proptastic: " + unwritten.Message);
        }
    }

    private Left Failing(string message, Func<string>? more = null) => new(message, $"spec {spec.Name}", more ?? (() => ""));

    /// <summary>Those of <paramref name="candidates"/> the code's state is, and whose <c>last</c> is <paramref name="step"/>'s when one is given.</summary>
    private List<string> Matching(IEnumerable<string> candidates, Dictionary<string, Tla> projected, SpecStep? step) =>
        [.. candidates.Where(id => graph.States.TryGetValue(id, out var state) && Tla.IsState(state, projected) && (step is null || step.IsLast(state.GetValueOrDefault("last"))))];

    /// <summary>The states the spec's edges for <paramref name="step"/> reach from where the run is.</summary>
    private List<string> Allowed(SpecStep step) =>
        [.. at.SelectMany(from => graph.Next.GetValueOrDefault((from, step.Action)) ?? [])
            .Where(to => step.IsLast(graph.States[to].GetValueOrDefault("last"))).Distinct()];

    /// <summary>The spec's states <paramref name="ids"/>, each its variables in <paramref name="keys"/> only: what's shown of them.</summary>
    private List<IReadOnlyDictionary<string, Tla>> Shown(IEnumerable<string> ids, Dictionary<string, Tla> keys) =>
        [.. ids.Select(id => (IReadOnlyDictionary<string, Tla>)graph.States[id].Where(variable => keys.ContainsKey(variable.Key)).ToDictionary())];

    /// <summary>The failure of a step the spec doesn't allow: the step, then <paramref name="detail"/>, said now; then which invariants the code's state keeps, said once it's shown.</summary>
    private Left NotAllowed((int Count, Stateful.Said Said) taken, string detail, Dictionary<string, Tla> did, SpecStep step)
    {
        var last = step.Tla(invariants.Config.ModelValues);
        var variables = graph.Variables;
        string More() => string.Concat(invariants.Said(did, variables, last).Select(line => "\n" + line));
        return Failing($"does not follow {Named} (TLA+)\nstep {taken.Count} is not one spec {spec.Name} allows: {taken.Said.Shown.Flat}\n{detail}", More);
    }

    public void Counted()
    {
        runs++;
        changed += pending.Changed;
        left += pending.Left;
        foreach (var action in pending.Taken)
        {
            taken[action] = taken.GetValueOrDefault(action) + 1;
        }
        reached.UnionWith(pending.Edges);
        pending = new Pending();
    }

    /// <summary>
    /// <c>followed spec Reserve 1 on 100 runs (TLC: 154 states, 57 of 204 edges reached) ·
    /// actions Reserve 118 · … · left the model 0%</c>, then how sure it is of runs drawn as these
    /// were, and a warning when over half the changing steps left the model.
    /// </summary>
    public string Claim(int random)
    {
        var share = SpecActions.Share(left, changed + left);
        var claim = $"followed {Named} on {Run.Counted(runs, "run", "runs")} (TLC: {Grouped(graph.States.Count)} states, "
            + $"{Grouped(reached.Count)} of {Grouped(graph.Edges)} edges reached) · actions {actions.Listed(taken)} · left the model {share}%";
        return claim + HowSure.Told(random, Unit) + SpecActions.Warned(share);
    }

    private static string Grouped(int count) => count.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);

    public Unit Unit => Unit.Runs;

    public Unmet? Floor(Seed seed, string? rerun) => actions.Floor(taken, runs, seed, rerun);

    public void Said(JsonObject @event) => actions.Said(taken, @event);

    /// <summary>What one run did: the actions its steps took, the edges they reached, and its steps that changed the state within the model and that left it.</summary>
    private sealed class Pending
    {
        internal List<string> Taken { get; } = [];

        internal List<(string, string)> Edges { get; } = [];

        internal int Changed { get; set; }

        internal int Left { get; set; }
    }
}

/// <summary>A spec's actions, as a pass counts the steps of each and the floor holds them: every action came up, or <c>.Unreachable</c> says why it can't.</summary>
internal sealed record SpecActions(string Spec, string Version, IReadOnlyList<string> Actions, IReadOnlyList<Unreachable> Unreachable)
{
    /// <summary>Refused when <paramref name="unreachable"/> names an action spec <paramref name="name"/> hasn't.</summary>
    internal static void Refuse(IReadOnlyList<Unreachable> unreachable, string name, IReadOnlyList<string> actions)
    {
        if (unreachable.FirstOrDefault(said => !actions.Contains(said.Outcome)) is { } unknown)
        {
            throw new ModelFailure($"proptastic: spec {name} has no action {unknown.Outcome}: it has {string.Join(", ", actions)}");
        }
    }

    /// <summary><c>Reserve 412 · Expire unreachable (no clock here)</c>: each action, as a pass says it, with the steps <paramref name="taken"/> of each.</summary>
    internal string Listed(IReadOnlyDictionary<string, int> taken) =>
        string.Join(" · ", Actions.Select(action => Why(action) is { } why
            ? $"{action} unreachable ({why})"
            : action + " " + taken.GetValueOrDefault(action).ToString("N0", System.Globalization.CultureInfo.InvariantCulture)));

    private string? Why(string action) => Unreachable.FirstOrDefault(said => said.Outcome == action)?.Reason;

    /// <summary>The share of <paramref name="steps"/> that <paramref name="left"/> is, in whole percent, rounded half up.</summary>
    internal static int Share(int left, int steps) => steps == 0 ? 0 : ((200 * left) + steps) / (2 * steps);

    /// <summary>The warning a pass ends with when over half the changing steps left the model; nothing otherwise.</summary>
    internal static string Warned(int share) =>
        share > 50 ? "\n! most steps left the model: widen the constants TLC checked, or draw steps within them" : "";

    /// <summary>What the run fails with when an action never came up and isn't said to be unreachable, or came up though it's said to be, saying how to see it again; null when neither is so.</summary>
    internal Unmet? Floor(IReadOnlyDictionary<string, int> taken, int runs, Seed seed, string? rerun)
    {
        var again = rerun is null ? "" : "\n  rerun: " + rerun;
        foreach (var action in Actions)
        {
            var count = taken.GetValueOrDefault(action);
            if (Why(action) is { } said && count > 0)
            {
                return new(action, $"spec {Spec}'s action {action} came up {Run.Counted(count, "time", "times")} (seed {seed}), but {Dialect.Hinted(".Unreachable")} said: {said}{again}");
            }
            if (Why(action) is null && count == 0)
            {
                return new(
                    action,
                    $"spec {Spec}'s action {action} never came up in {Run.Counted(runs, "run", "runs")} (seed {seed}), so following it said nothing of that step: "
                    + $"widen the steps, or say why it can't with {Dialect.Hinted($".Unreachable({Escaping.Quoted(action)}, \"…\")")}{again}");
            }
        }
        return null;
    }

    /// <summary>What a pass's event says of the spec: a model of the kind <c>TLA+</c>, which proves none, and each of its actions as an outcome, with the steps taken of each.</summary>
    internal void Said(IReadOnlyDictionary<string, int> taken, JsonObject @event)
    {
        @event["model"] = new JsonObject { ["name"] = Spec, ["version"] = Version, ["kind"] = "TLA+", ["proved"] = new JsonArray() };
        @event["outcomes"] = new JsonArray([.. Actions.Select(action =>
        {
            var outcome = new JsonObject { ["name"] = action, ["about"] = null, ["count"] = taken.GetValueOrDefault(action) };
            if (Why(action) is { } why)
            {
                outcome["unreachable"] = why;
            }
            return (JsonNode?)outcome;
        })]);
    }
}
