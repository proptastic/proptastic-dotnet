using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Proptastic.Modelling;

namespace Proptastic.Specs;

/// <summary>
/// A spec with no graph beside it, whose steps TLC judges (decision 110): its config, the module
/// <see cref="FollowedModule"/> writes for it, its variables, and the operators that start and step it.
/// </summary>
internal sealed class TracedSpec
{
    /// <summary>Spec <paramref name="files"/>, its module <paramref name="module"/> and its config; refused where it can't be followed.</summary>
    internal TracedSpec(SpecFiles files, string module)
    {
        Config = new SpecConfig(files);
        try
        {
            Followed = FollowedModule.Of(module, Config.Config);
            Initial = Followed.Configured("INIT");
            Next = Followed.Configured("NEXT");
        }
        catch (NotFollowable refused)
        {
            throw new ModelFailure($"proptastic: {files.Module} can't be followed: {refused.Message}");
        }
        Variables = [.. Config.Variables.Where(variable => variable != "last")];
    }

    internal SpecConfig Config { get; }

    internal FollowedModule Followed { get; }

    /// <summary>The spec's variables, <c>last</c> left out.</summary>
    internal IReadOnlyList<string> Variables { get; }

    /// <summary>The operators its followed module's config names: <c>FollowedInit</c> and <c>FollowedNext</c>.</summary>
    internal string Initial { get; }

    internal string Next { get; }

    /// <summary>The header of a module proptastic writes, <paramref name="name"/>, saying what it's for: its name, what it extends, and its model values and variable.</summary>
    internal string Header(string name, string purpose)
    {
        var models = Config.ModelValues;
        var constants = models.Count == 0 ? "" : $"CONSTANTS {string.Join(", ", models)}\n\n";
        return $"---- MODULE {name} ----\n\\* Written by proptastic: {purpose}\nEXTENDS {Followed.Name}, TLC\n\n{constants}VARIABLE traced\n\n";
    }

    /// <summary>What TLC prints of the module <paramref name="name"/>, <paramref name="text"/>, beside the followed module, at the config's constants.</summary>
    internal string Run(Tlc tlc, string name, string text, TimeSpan limit) =>
        tlc.Run(name, [new Tlc.Written(Followed.Name, Followed.Module), new Tlc.Written(name, text)], Config.ConstantsConfig + "INIT TracedInit\nNEXT TracedNext\n", (Config.Directory, limit));

    /// <summary><c>[position |-&gt; 80, status |-&gt; (A :&gt; "new")]</c>: a state, every spec variable given.</summary>
    internal string Record(IReadOnlyDictionary<string, Tla> state) =>
        "[" + string.Join(", ", Variables.Where(state.ContainsKey).Select(variable => $"{variable} |-> {state[variable].Written(Config.ModelValues)}")) + "]";

    /// <summary>Refused with TLC's error, or <paramref name="otherwise"/>, unless TLC finished having printed what it was asked.</summary>
    internal static void Finished(string printed, string otherwise)
    {
        if (!printed.Contains("Model checking completed. No error has been found.", StringComparison.Ordinal))
        {
            throw new TlcFailure(Tlc.Error(printed, otherwise));
        }
    }
}

/// <summary>A step, by the ids of its states and its <c>last</c>, from 1; a run's first state is a step with no <c>last</c> and no state after, as TLC judges whether the spec starts there.</summary>
internal readonly record struct TracedStep(int Before, int Last, int After)
{
    internal static TracedStep Start(int state) => new(state, 0, 0);

    /// <summary>Whether it's a run's first state.</summary>
    internal bool First => Last == 0;
}

/// <summary>What TLC said of a step.</summary>
internal enum TlcVerdict
{
    /// <summary>The spec's step for it: what the step's action, with its arguments, reaches.</summary>
    Taken,

    /// <summary>It changed nothing, where the spec has no such step.</summary>
    Unchanged,

    /// <summary>Not one the spec allows; for a first state, not one it starts from.</summary>
    NotAllowed,
}

/// <summary>
/// The steps one property's runs took, each distinct step once: the state before it, the step as
/// the spec's <c>last</c> names it, and the state after (decision 110). What TLC said of a step is
/// kept: a step is judged once, however often the runs, or a shrink, take it.
/// </summary>
internal sealed class TracedSteps
{
    private readonly Numbered<StateKey> states = new();
    private readonly Numbered<Tla> lasts = new();
    private readonly List<TracedStep> order = [];
    private readonly Dictionary<TracedStep, int> places = [];
    private readonly List<int> times = [];
    private readonly Dictionary<TracedStep, TlcVerdict> verdicts = [];

    /// <summary>The id of <paramref name="state"/>, a spec variable to each value.</summary>
    internal int State(IReadOnlyDictionary<string, Tla> state) => states.Of(new StateKey(state));

    /// <summary>The id of <paramref name="last"/>, <c>&lt;&lt;"Reserve", "B"&gt;&gt;</c>.</summary>
    internal int Last(Tla last) => lasts.Of(last);

    internal IReadOnlyDictionary<string, Tla> StateAt(int id) => states.Items[id - 1].State;

    internal Tla LastAt(int id) => lasts.Items[id - 1];

    /// <summary>A run took <paramref name="step"/>, or started from it.</summary>
    internal void Took(TracedStep step)
    {
        if (places.TryGetValue(step, out var place))
        {
            times[place]++;
            return;
        }
        places[step] = order.Count;
        order.Add(step);
        times.Add(1);
    }

    internal TlcVerdict? VerdictOf(TracedStep step) => verdicts.TryGetValue(step, out var verdict) ? verdict : null;

    /// <summary>The steps the runs took that TLC hasn't judged, in the order they were first taken.</summary>
    internal List<TracedStep> Unjudged => [.. order.Where(step => !verdicts.ContainsKey(step))];

    internal void Judged(IReadOnlyDictionary<TracedStep, TlcVerdict> said)
    {
        foreach (var (step, verdict) in said)
        {
            verdicts[step] = verdict;
        }
    }

    internal bool AnyNotAllowed => verdicts.ContainsValue(TlcVerdict.NotAllowed);

    /// <summary>How many steps the runs took, first states left out.</summary>
    internal int Steps => order.Zip(times).Where(taken => !taken.First.First).Sum(taken => taken.Second);

    /// <summary>How many distinct steps the runs took, first states left out.</summary>
    internal int Distinct => order.Count(step => !step.First);

    /// <summary>How many steps the runs took of each action: those TLC said were the spec's step for them, or every step when TLC hasn't judged them.</summary>
    internal Dictionary<string, int> ByAction
    {
        get
        {
            var counted = new Dictionary<string, int>();
            foreach (var (step, taken) in order.Zip(times).Where(pair => !pair.First.First && VerdictOf(pair.First) is null or TlcVerdict.Taken))
            {
                var action = Action(LastAt(step.Last));
                counted[action] = counted.GetValueOrDefault(action) + taken;
            }
            return counted;
        }
    }

    /// <summary>The action <paramref name="last"/> names, <c>Reserve</c> of <c>&lt;&lt;"Reserve", "B"&gt;&gt;</c>.</summary>
    internal static string Action(Tla last) => last is Tla.Seq { Items: [Tla.Text action, ..] } ? action.Value : "";

    /// <summary>A state as a key: its variables, compared by value.</summary>
    private sealed class StateKey(IReadOnlyDictionary<string, Tla> state) : IEquatable<StateKey>
    {
        private readonly KeyValuePair<string, Tla>[] sorted = [.. state.OrderBy(variable => variable.Key, StringComparer.Ordinal)];

        internal IReadOnlyDictionary<string, Tla> State => state;

        public bool Equals(StateKey? other) => other is not null && sorted.SequenceEqual(other.sorted);

        public override bool Equals(object? obj) => Equals(obj as StateKey);

        public override int GetHashCode() => sorted.Aggregate(sorted.Length, (hash, variable) => HashCode.Combine(hash, variable.Key, variable.Value.Plainly));
    }
}

/// <summary>Items numbered from 1 in the order first asked for.</summary>
internal sealed class Numbered<T>
    where T : notnull
{
    private readonly Dictionary<T, int> ids = [];

    internal List<T> Items { get; } = [];

    /// <summary>The number of <paramref name="item"/>, given it the first time it's asked for.</summary>
    internal int Of(T item)
    {
        if (ids.TryGetValue(item, out var known))
        {
            return known;
        }
        Items.Add(item);
        return ids[item] = Items.Count;
    }
}

/// <summary>
/// One TLC job that judges some of a property's steps, each once (decision 110): a module,
/// <c>&lt;Spec&gt;Traced</c>, that extends the followed module, holds the steps as data, and has TLC
/// ask the spec of each whether it allows it. Every spec variable is given, so TLC searches
/// nothing: each step is an initial state, the state before it, and is judged by its one step out.
/// TLC prints only the steps it doesn't find the spec's own, so a big job prints little.
/// </summary>
internal sealed partial class TlcTraces(TracedSpec spec)
{
    /// <summary>As long as TLC may take: a job of 200,000 steps took 5 s in the spike.</summary>
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(600);

    /// <summary>What <paramref name="tlc"/> says of each of <paramref name="judged"/>, which <paramref name="steps"/> holds; refused where it couldn't say.</summary>
    internal Dictionary<TracedStep, TlcVerdict> Judged(Tlc tlc, TracedSteps steps, IReadOnlyList<TracedStep> judged)
    {
        var name = spec.Config.Name + "Traced";
        try
        {
            var printed = spec.Run(tlc, name, Module(name, steps, judged), Limit);
            TracedSpec.Finished(printed, "it printed no verdict");
            return Verdicts(printed, judged);
        }
        catch (Exception untold) when (untold is TlcFailure or NotTla)
        {
            throw new ModelFailure($"proptastic: TLC couldn't judge spec {spec.Config.Name}'s steps: {untold.Message}");
        }
    }

    /// <summary>Each step's verdict: the spec's own step, unless TLC printed otherwise, <c>&lt;&lt;"proptastic", 12, "not"&gt;&gt;</c>.</summary>
    internal static Dictionary<TracedStep, TlcVerdict> Verdicts(string printed, IReadOnlyList<TracedStep> judged)
    {
        var verdicts = judged.Distinct().ToDictionary(step => step, _ => TlcVerdict.Taken);
        foreach (Match said in Said().Matches(printed))
        {
            if (int.TryParse(said.Groups["step"].Value, System.Globalization.CultureInfo.InvariantCulture, out var place) && place >= 1 && place <= judged.Count)
            {
                verdicts[judged[place - 1]] = said.Groups["verdict"].Value == "not" ? TlcVerdict.NotAllowed : TlcVerdict.Unchanged;
            }
        }
        return verdicts;
    }

    /// <summary>The module: the job's states, lasts and steps as data, numbered from 1 in the order the steps use them, and the init and next that judge each step.</summary>
    internal string Module(string name, TracedSteps steps, IReadOnlyList<TracedStep> judged)
    {
        var states = new Numbered<int>();
        var lasts = new Numbered<int>();
        var rows = new List<string>();
        foreach (var step in judged)
        {
            var before = states.Of(step.Before);
            var last = step.First ? 0 : lasts.Of(step.Last);
            var after = step.First ? 0 : states.Of(step.After);
            rows.Add($"<<{before}, {last}, {after}>>");
        }
        var records = states.Items.Select(id => spec.Record(steps.StateAt(id)));
        var written = lasts.Items.Select(id => steps.LastAt(id).Written(spec.Config.ModelValues));
        var header = spec.Header(name, $"steps a property's runs took, each judged by spec {spec.Config.Name}.");
        return header + "TracedStates == <<\n  " + string.Join(",\n  ", records) + "\n>>\n\nTracedLasts == <<" + string.Join(", ", written)
            + ">>\n\nTracedSteps == <<" + string.Join(", ", rows) + ">>\n\n" + Verdicting + Judging + "====\n";
    }

    /// <summary>Each step an initial state, the state before it, and the step out of it that judges it.</summary>
    private string Judging
    {
        get
        {
            var initial = spec.Variables.Select(variable => $"{variable} = TracedStates[TracedSteps[traced][1]].{variable}");
            return "TracedInit == /\\ traced \\in DOMAIN TracedSteps\n              /\\ last = <<\"Init\">>\n              /\\ "
                + string.Join("\n              /\\ ", initial) + $"\nTracedNext == UNCHANGED <<traced, last, {string.Join(", ", spec.Variables)}>> /\\ TracedJudged\n";
        }
    }

    /// <summary>
    /// A step's verdict: the spec's step if the spec reaches the state after by the step's action,
    /// unchanged if it changed nothing where the spec has no such step, else not allowed. A run's
    /// first state is judged by the spec's init. TLC prints each verdict but the spec's step.
    /// </summary>
    private string Verdicting
    {
        get
        {
            var primed = string.Join(" /\\ ", spec.Variables.Select(variable => $"{variable}' = after.{variable}"));
            return new StringBuilder()
                .Append("TracedVerdict(step) ==\n  LET after == TracedStates[step[3]]\n      done == TracedLasts[step[2]]\n")
                .Append(System.Globalization.CultureInfo.InvariantCulture, $"  IN IF ENABLED (last' = done /\\ {primed} /\\ {spec.Next}) THEN \"taken\"\n")
                .Append(System.Globalization.CultureInfo.InvariantCulture, $"     ELSE IF TracedStates[step[1]] = after /\\ ~ENABLED (last' = done /\\ {spec.Next})\n")
                .Append("          THEN \"unchanged\"\n     ELSE \"not\"\nTracedJudged ==\n  LET step == TracedSteps[traced]\n")
                .Append(System.Globalization.CultureInfo.InvariantCulture, $"      verdict == IF step[2] = 0 THEN IF {spec.Initial} THEN \"taken\" ELSE \"not\"\n")
                .Append("                 ELSE TracedVerdict(step)\n  IN verdict = \"taken\" \\/ PrintT(<<\"proptastic\", traced, verdict>>)\n")
                .ToString();
        }
    }

    [GeneratedRegex("^<<\"proptastic\", (?<step>[0-9]+), \"(?<verdict>unchanged|not)\">>\\r?$", RegexOptions.Multiline)]
    private static partial Regex Said();
}

/// <summary>
/// What a failure TLC traces found says of the step the spec doesn't allow (decision 110), from one
/// more TLC run, made only for the failure that's shown: the states the spec allows from the state
/// before the step, by the step's action, and which of the config's invariants the code's state
/// keeps. It's the same message the graph gives.
/// </summary>
internal sealed partial class TracedJudge(TracedSpec spec, Invariants invariants, Tlc tlc)
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(60);

    /// <summary>Whether the invariants are said: the config names some, and it isn't a mutant's run.</summary>
    private bool Names => invariants.Config.Invariants.Count > 0 && !invariants.Mutant;

    /// <summary><c>allowed …</c>, <c>did …</c> and <c>differs …</c>, from what TLC says of the step, and which invariants the code's state keeps, each on a line of its own.</summary>
    internal string Detail(IReadOnlyDictionary<string, Tla> before, Tla last, IReadOnlyDictionary<string, Tla> did)
    {
        List<IReadOnlyDictionary<string, Tla>>? allowed;
        List<string> kept;
        try
        {
            var printed = Printed(before, last, did);
            kept = Names ? invariants.Kept(invariants.Printed(printed), did) : [];
            allowed = Allowed(printed);
        }
        catch (Exception untold) when (untold is TlcFailure or NotTla)
        {
            (allowed, kept) = (null, ["  TLC said " + untold.Message]);
        }
        var lines = allowed is null ? $"  did     {Tla.Variables(did)}" : TlaWriting.Detail(allowed, [before], did);
        return "\n" + lines + string.Concat(kept.Select(line => "\n" + line));
    }

    private string Printed(IReadOnlyDictionary<string, Tla> before, Tla last, IReadOnlyDictionary<string, Tla> did)
    {
        var name = spec.Config.Name + "Step";
        var printed = spec.Run(tlc, name, Module(name, before, last, did), Limit);
        TracedSpec.Finished(printed, "nothing of the step");
        return printed;
    }

    /// <summary>Each state TLC printed the spec allows, <c>&lt;&lt;"proptastic allowed", [x |-&gt; 4]&gt;&gt;</c>, each once.</summary>
    internal static List<IReadOnlyDictionary<string, Tla>> Allowed(string printed)
    {
        var found = new List<IReadOnlyDictionary<string, Tla>>();
        foreach (Match said in AllowedLine().Matches(printed))
        {
            Tla read;
            try
            {
                read = TlaReader.Read(said.Groups["state"].Value);
            }
            catch (NotTla)
            {
                continue;
            }
            if (read is Tla.Map map)
            {
                var state = map.Entries.ToDictionary(entry => entry.Key, entry => entry.Value);
                if (!found.Any(known => Tla.IsState(known, state) && known.Count == state.Count))
                {
                    found.Add(state);
                }
            }
        }
        return found;
    }

    /// <summary>The module: two initial states, the one before the step, whose only step out is the step's action, printing each state it reaches, and the code's, printing each invariant.</summary>
    internal string Module(string name, IReadOnlyDictionary<string, Tla> before, Tla last, IReadOnlyDictionary<string, Tla> did)
    {
        var models = spec.Config.ModelValues;
        var written = last.Written(models);
        var printing = Names ? string.Concat(invariants.Config.Invariants.Select(invariant => $"     /\\ PrintT(<<\"{invariant}\", {invariant}>>)\n")) : "";
        var header = spec.Header(name, $"what spec {spec.Config.Name} allows of a step it doesn't, and the invariants of the code's state.");
        var reached = string.Join(", ", spec.Variables.Select(variable => $"{variable} |-> {variable}'"));
        return header + "TracedInit ==\n  \\/ /\\ traced = \"before\" /\\ last = <<\"Init\">>\n" + Assigned(before, models)
            + $"  \\/ /\\ traced = \"did\" /\\ last = {written}\n" + Assigned(did, models) + printing
            + $"TracedNext ==\n  \\/ /\\ traced = \"before\" /\\ traced' = \"allowed\" /\\ last' = {written} /\\ {spec.Next}\n"
            + $"     /\\ PrintT(<<\"proptastic allowed\", [{reached}]>>)\n"
            + $"  \\/ /\\ traced # \"before\" /\\ UNCHANGED <<traced, last, {string.Join(", ", spec.Variables)}>>\n====";
    }

    /// <summary><c>     /\ x = 4</c>, a line for each variable the state gives.</summary>
    private string Assigned(IReadOnlyDictionary<string, Tla> state, IReadOnlyList<string> models) =>
        string.Concat(spec.Variables.Where(state.ContainsKey).Select(variable => $"     /\\ {variable} = {state[variable].Written(models)}\n"));

    [GeneratedRegex("^<<\"proptastic allowed\", (?<state>.*)>>\\r?$", RegexOptions.Multiline)]
    private static partial Regex AllowedLine();
}
