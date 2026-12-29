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
/// One property's runs following a spec that has no graph, by TLC traces (decision 110). Each
/// run's steps are kept as it goes; once the runs are done, each distinct step goes to TLC, in one
/// job, at the constants the spec's config sets. If TLC doesn't allow one, the runs are run again,
/// each step judged as it's taken from what TLC said, so the first run that took it fails there and
/// shrinks as any failure does. A step a shrink reaches that TLC hasn't judged goes to TLC when its
/// run ends, with the run's other new steps. A state whose values are past TLC's 32-bit integers
/// left the model, as a state outside the constants does: counted, and the rest of that run isn't
/// checked. TLC judges a step from the whole state, so the state must give every variable the
/// spec declares.
/// </summary>
internal sealed class SpecTraces<TState> : ISpecRoute<TState>
{
    private readonly Spec<TState> spec;
    private readonly TracedSpec traced;
    private readonly SpecActions actions;
    private readonly Invariants invariants;
    private readonly TracedSteps steps = new();

    /// <summary>The steps the run being played took, committed once the run counts it.</summary>
    private List<TracedStep> run = [];

    /// <summary>The steps the run took, judging, that TLC hasn't judged yet: judged when the run ends.</summary>
    private readonly List<Taken> pending = [];

    /// <summary>The TLC that judges each step as it's taken, as it does once TLC found one it doesn't allow; none till then.</summary>
    private Tlc? judging;

    private int runs;
    private int left;
    private int leftThisRun;

    /// <summary>Whether the run has left the model.</summary>
    private bool outside;

    /// <summary>The state the run is at.</summary>
    private int at;

    internal SpecTraces(Spec<TState> spec, TracedSpec traced, (string Version, Invariants Invariants) read, IReadOnlyList<Unreachable> unreachable)
    {
        this.spec = spec;
        this.traced = traced;
        invariants = read.Invariants;
        actions = new SpecActions(spec.Name, read.Version, traced.Followed.Actions, unreachable);
    }

    /// <summary>A step a run took, and what its failure names: the steps up to it and the state it reached.</summary>
    private sealed record Taken(TracedStep Step, (IReadOnlyList<Stateful.Said> Taken, string? State) Through);

    private Tlc? Tlc => invariants.Tlc;

    private string Named => $"spec {spec.Name} {actions.Version}";

    /// <summary>What watches the steps for it.</summary>
    public Watching<TState> Watching => new(Started, Stepped) { End = Ended };

    public bool JudgesLater => true;

    public Unit Unit => Unit.Runs;

    /// <summary>A run starting from <paramref name="state"/>: kept, unless it's outside the model.</summary>
    private void Started(TState state)
    {
        (run, leftThisRun) = ([], 0);
        pending.Clear();
        var projected = Given(state);
        outside = !spec.Within(state) || projected.Values.Any(Beyond);
        if (outside)
        {
            return;
        }
        at = steps.State(projected);
        var first = TracedStep.Start(at);
        run.Add(first);
        if (judging is { } tlc)
        {
            Judged(new Taken(first, ([], Trace.StateText(state))), tlc);
        }
    }

    /// <summary>The step <paramref name="drawn"/>, the last of <paramref name="taken"/>, which reached <paramref name="state"/>: kept, unless the run left the model.</summary>
    private void Stepped(TState state, IReadOnlyList<SaidLater> taken, DrawnStep<TState> drawn)
    {
        if (outside || !spec.Within(state))
        {
            Leave();
            return;
        }
        var projected = Given(state);
        var last = new SpecStep(drawn.Name, drawn.Arguments).Last;
        if (projected.Values.Any(Beyond) || Beyond(last))
        {
            Leave();
            return;
        }
        var step = new TracedStep(at, steps.Last(last), steps.State(projected));
        run.Add(step);
        at = step.After;
        if (judging is { } tlc)
        {
            Judged(new Taken(step, ([.. taken.Select(later => later.Said)], Trace.StateText(state))), tlc);
        }
    }

    private void Leave()
    {
        outside = true;
        leftThisRun++;
    }

    /// <summary>The step <paramref name="taken"/>, judged by <paramref name="tlc"/>: fails at a step TLC didn't allow; one TLC hasn't judged waits for the run's end.</summary>
    private void Judged(Taken taken, Tlc tlc)
    {
        switch (steps.VerdictOf(taken.Step))
        {
            case null:
                pending.Add(taken);
                break;
            case TlcVerdict.NotAllowed:
                // A step before it TLC hasn't judged fails first, if it's one TLC doesn't allow.
                Ended();
                throw Failed(taken, tlc);
            default:
                break;
        }
    }

    /// <summary>The run ended: the steps it took that TLC hasn't judged go to TLC, failing at the first it doesn't allow.</summary>
    private void Ended()
    {
        if (judging is not { } tlc || pending.Count == 0)
        {
            return;
        }
        var waiting = pending.ToList();
        pending.Clear();
        try
        {
            steps.Judged(new TlcTraces(traced).Judged(tlc, steps, [.. waiting.Select(taken => taken.Step).Distinct()]));
        }
        catch (ModelFailure refused)
        {
            throw Failing(refused.Message);
        }
        if (waiting.FirstOrDefault(taken => steps.VerdictOf(taken.Step) == TlcVerdict.NotAllowed) is { } refusedStep)
        {
            throw Failed(refusedStep, tlc);
        }
    }

    /// <summary>The failure at a step TLC didn't allow: a first state as the graph's is, a step as one, what the spec allowed, which TLC says, said once it's shown.</summary>
    private Left Failed(Taken taken, Tlc tlc)
    {
        var step = taken.Step;
        var before = steps.StateAt(step.Before);
        if (step.First)
        {
            return new Left($"the state steps start from, {Tla.Plain(before)}, isn't one of spec {spec.Name}'s initial states", Key, () => "") { Through = taken.Through };
        }
        var judge = new TracedJudge(traced, invariants, tlc);
        var (last, did) = (steps.LastAt(step.Last), steps.StateAt(step.After));
        var shown = taken.Through.Taken.Count > 0 ? taken.Through.Taken[^1].Shown.Flat : "";
        var message = $"does not follow {Named} (TLA+)\nstep {taken.Through.Taken.Count} is not one spec {spec.Name} allows: {shown}";
        return new Left(message, Key, () => judge.Detail(before, last, did)) { Through = taken.Through };
    }

    private string Key => $"spec {spec.Name}";

    private Left Failing(string message) => new(message, Key, () => "");

    /// <summary>The state's variables, refused unless they're every variable the spec declares, and only those.</summary>
    private Dictionary<string, Tla> Given(TState state)
    {
        Dictionary<string, Tla> projected;
        try
        {
            projected = spec.Variables(state);
        }
        catch (NotTla unwritten)
        {
            throw Failing("proptastic: " + unwritten.Message);
        }
        if (traced.Variables.FirstOrDefault(variable => !projected.ContainsKey(variable)) is { } missing)
        {
            throw Refused($"the state doesn't give its variable {missing}");
        }
        if (projected.Keys.Order(StringComparer.Ordinal).FirstOrDefault(key => !traced.Variables.Contains(key)) is { } extra)
        {
            throw Refused($"{extra} isn't one of its variables");
        }
        return projected;
    }

    private Left Refused(string why) => Failing($"proptastic: spec {spec.Name} has no graph, so TLC judges each step from the whole state, and {why}");

    /// <summary>Whether a number in <paramref name="value"/>, or a key of digits, is past TLC's 32-bit integers.</summary>
    internal static bool Beyond(Tla value) => value switch
    {
        Tla.Number number => !int.TryParse(number.Digits, System.Globalization.CultureInfo.InvariantCulture, out _),
        Tla.Seq seq => seq.Items.Any(Beyond),
        Tla.SetOf set => set.Members.Any(Beyond),
        Tla.Map map => map.Entries.Any(entry => (Tla.Whole(entry.Key) && !int.TryParse(entry.Key, System.Globalization.CultureInfo.InvariantCulture, out _)) || Beyond(entry.Value)),
        _ => false,
    };

    public void Counted()
    {
        runs++;
        left += leftThisRun;
        foreach (var step in run)
        {
            steps.Took(step);
        }
        (run, leftThisRun) = ([], 0);
    }

    /// <summary>Every step the runs took goes to TLC, each distinct one once: whether it allowed them all. If not, from now on each step is judged as it's taken.</summary>
    public bool FailedLater()
    {
        if (Tlc is not { } tlc)
        {
            return false;
        }
        if (steps.Unjudged is { Count: > 0 } unjudged)
        {
            steps.Judged(new TlcTraces(traced).Judged(tlc, steps, unjudged));
        }
        judging = steps.AnyNotAllowed ? tlc : null;
        return judging is not null;
    }

    /// <summary>
    /// <c>followed spec Reserve sha256:1a2b3c4d on 100 runs (TLC traces: 5,000 steps, 4,302
    /// distinct) · actions Reserve 412 · … · left the model 0%</c>, how sure it is, then the warnings.
    /// </summary>
    public string Claim(int random)
    {
        var taken = steps.ByAction;
        var share = SpecActions.Share(left, taken.Values.Sum() + left);
        var unjudged = Tlc is null ? "\n! the steps weren't checked: set PROPTASTIC_TLC to TLC's tla2tools.jar" : "";
        return $"followed {Named} on {Run.Counted(runs, "run", "runs")} (TLC traces: {Grouped(steps.Steps)} steps, {Grouped(steps.Distinct)} distinct) · actions "
            + actions.Listed(taken) + $" · left the model {share}%" + HowSure.Told(random, Unit) + SpecActions.Warned(share) + unjudged;
    }

    private static string Grouped(int count) => count.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);

    public Unmet? Floor(Seed seed, string? rerun) => actions.Floor(steps.ByAction, runs, seed, rerun);

    public void Said(JsonObject @event) => actions.Said(steps.ByAction, @event);
}
