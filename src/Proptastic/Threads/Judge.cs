using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Proptastic.Json;
using Proptastic.Report;
using Proptastic.Running;

namespace Proptastic.Stateful;

/// <summary>What a schedule did: the steps the threads took, its events, the state they left, how it ended if not with every thread done, and the first steps it took, by their place among those drawn.</summary>
internal sealed record Scheduled<TState>(TState State, Pool Pool)
{
    internal IReadOnlyList<Call> Calls { get; init; } = [];

    internal IReadOnlyList<Move> Events { get; init; } = [];

    internal Stopped? Ended { get; init; }

    internal List<int> First { get; } = [];

    /// <summary>What its steps ran outside it, as the rewritten code said: <c>Parallel.ForAsync at Bank.cs:12</c>.</summary>
    internal IReadOnlyList<string> Outside { get; init; } = [];

    /// <summary>The first steps it took, each with the handles it kept, as a failure shows them: <c>var counter1 = open()</c>.</summary>
    internal List<Said> FirstSaid { get; } = [];
}

/// <summary>One run's search: every schedule with up to <paramref name="Most"/> preemptions, <paramref name="Schedules"/> of them; no bound for a run that finished none.</summary>
internal sealed record Explored(int? Most, int Schedules);

/// <summary>Steps played on threads: each run on every schedule within the bound, each schedule judged.</summary>
internal static class OnThreads
{
    /// <summary>The most preemptions a schedule makes.</summary>
    internal const int MostPreemptions = 2;

    /// <summary>The most schedules a try runs.</summary>
    internal const int MostSchedules = 1000;

    /// <summary>
    /// Plays <paramref name="run"/> on every schedule within the bound, fewest preemptions first,
    /// up to 1,000, throwing the failure of the first that goes wrong: the check of a property on
    /// threads. How many schedules it played; what it searched goes to <paramref name="searched"/>.
    /// Each bound's search runs every schedule within it, the fewer preemptions' among them, so a
    /// run that reaches the cap partway through a bound has searched in full only the bound before it.
    /// Each schedule's answers must be <paramref name="model"/>'s too, these steps on the state it
    /// gives, where there's one (decision 209).
    /// </summary>
    internal static int Play<TState>(Steps<TState> steps, Threaded<TState> run, Searched? searched = null, Steps<TState>? model = null)
    {
        var (schedules, full) = (0, new Explored(null, 0));
        for (var bound = 0; bound <= MostPreemptions; bound++)
        {
            var explorer = new Explorer(bound);
            var within = 0;
            do
            {
                if (schedules == MostSchedules)
                {
                    searched?.Add(full.Most is null ? new Explored(null, within) : full);
                    return schedules;
                }
                schedules++;
                within++;
                PlayedOne(steps, run, explorer, (searched, model));
            }
            while (explorer.Next());
            full = new Explored(bound, within);
        }
        searched?.Add(full);
        return schedules;
    }

    /// <summary>
    /// Runs <paramref name="run"/> on the schedule <paramref name="explorer"/> picks: the first
    /// steps on this thread, then the threads', each on a thread of proptastic's own from
    /// <paramref name="hands"/>. What it did.
    /// </summary>
    internal static Scheduled<TState> Schedule<TState>(Steps<TState> steps, Threaded<TState> run, Explorer explorer, Hands hands)
    {
        var scheduled = TakenFirst(steps, run, hands);
        if (scheduled.Ended is not null)
        {
            return scheduled;
        }
        // From the threads' first step to their last, the schedule has a deadline of its own: one that
        // doesn't end fails as stuck, which says more than a hang.
        using var untimed = Proptastic.Search.Watch.OwnDeadline();
        var control = new Control(run.Threads.Count, explorer);
        var shared = new Shared(control, hands);
        var taking = hands.Taken(run.Threads.Count);
        for (var thread = 0; thread < taking.Count; thread++)
        {
            var jobs = run.Threads[thread].Select(drawn => (Func<Took>)(() => StepsTaken.Took(steps, drawn, scheduled.State, scheduled.Pool))).ToList();
            var worker = new Worker(shared, thread);
            taking[thread].Give(() => worker.TakeAll(jobs));
        }
        shared.Locked(held => held.Decide(null));
        shared.Awaited(Schedules.StuckAfter);
        // Read while the schedule is held, so a stuck thread that comes back later changes nothing.
        return shared.Locked(held =>
        {
            hands.Kept([.. taking, .. held.SpawnedHands], held.LeftBehind);
            return scheduled with { Calls = [.. held.Calls], Events = [.. held.Events], Ended = held.Ended, Outside = [.. held.Outside] };
        });
    }

    /// <summary>What a failure says of a step taken again alone, as the judging takes them, that didn't come back.</summary>
    private static string AloneStuck =>
        $"a step taken alone, as proptastic takes the steps one at a time for an order that fits, didn't come back to proptastic in {Schedules.Shown(Schedules.StuckAfter)}: "
        + "it waits on something only another step gives, or it never ends. It's left running, as .NET can't stop a thread";

    /// <summary>Plays the schedule <paramref name="explorer"/> is at, and judges it, against the model where there's one, throwing where it goes wrong.</summary>
    private static void PlayedOne<TState>(Steps<TState> steps, Threaded<TState> run, Explorer explorer, (Searched? Searched, Steps<TState>? Model) also)
    {
        var result = Schedule(steps, run, explorer, Hands.Shared);
        also.Searched?.RanOutside(result.Outside);
        if (!Guarded.Ran(Hands.Shared, () => Judged(steps, result, run, also.Model), out _))
        {
            throw Traced(AloneStuck, "stuck", run, result);
        }
    }

    /// <summary>
    /// A new state with the first steps of <paramref name="run"/> taken on it, on a thread from
    /// <paramref name="hands"/>, so one that doesn't come back fails the run, stuck, rather than
    /// hang it: one at a time with no point between, each invariant checked after each taken.
    /// </summary>
    private static Scheduled<TState> TakenFirst<TState>(Steps<TState> steps, Threaded<TState> run, Hands hands)
    {
        var taking = new Taking();
        if (Guarded.Ran(hands, () => Alone(steps, run, taking), out var scheduled))
        {
            return scheduled;
        }
        // stuck, the first steps never gave a state back, and a stuck run's state is never read
        var stuck = new Scheduled<TState>(default!, new Pool()) { Ended = new Stopped(Stop.Stuck, FirstStuck(run, taking)) };
        lock (taking)
        {
            stuck.FirstSaid.AddRange(taking.Said);
        }
        return stuck;
    }

    /// <summary><c>step 2 of the first steps didn't come back to proptastic in 10 seconds: take()…</c>, or where the state's start didn't, that.</summary>
    private static string FirstStuck<TState>(Threaded<TState> run, Taking taking)
    {
        var wait = Schedules.Shown(Schedules.StuckAfter);
        lock (taking)
        {
            if (taking.Index < 0)
            {
                return $"the state's start didn't come back to proptastic in {wait}: it waits on something nothing will give, or it never ends. "
                    + "It's left running, as .NET can't stop a thread";
            }
            return $"step {taking.Said.Count + 1} of the first steps didn't come back to proptastic in {wait}: {run.First[taking.Index].Said.Shown.Flat}. "
                + "The first steps run one at a time, before the threads', so it waits on something no step will give, or it never ends. "
                + "It's left running, holding the state, as .NET can't stop a thread";
        }
    }

    /// <summary><c>deadlock: step 1 of the first steps, take(), waits for Handover.none, which no step can give, as the first steps run one at a time, before the threads'</c>.</summary>
    private static string FirstBlocked<TState>(Threaded<TState> run, int index, int number, Sync.Blocked blocked) =>
        $"deadlock: step {number} of the first steps, {run.First[index].Said.Shown.Flat}, {blocked.Message}, which no step can give, "
        + "as the first steps run one at a time, before the threads'";

    /// <summary>The first steps of <paramref name="run"/> taken on a new state, one at a time with no point between, each invariant checked after each, saying to <paramref name="taking"/> how far it got.</summary>
    private static Scheduled<TState> Alone<TState>(Steps<TState> steps, Threaded<TState> run, Taking taking)
    {
        var scheduled = new Scheduled<TState>(steps.Start(), new Pool());
        for (var index = 0; index < run.First.Count; index++)
        {
            taking.At(index);
            var took = StepsTaken.Took(steps, run.First[index], scheduled.State, scheduled.Pool);
            if (took.Ending == Ended.Skipped)
            {
                continue;
            }
            if (took.Thrown is Sync.Blocked blocked)
            {
                return scheduled with { Ended = new Stopped(Stop.Deadlock, FirstBlocked(run, index, scheduled.First.Count + 1, blocked)) };
            }
            scheduled.First.Add(index);
            var said = run.First[index].Said.Keeping([.. took.Kept]);
            scheduled.FirstSaid.Add(said);
            taking.Took(said);
            if (FirstStopped(steps, took, scheduled) is { } stopped)
            {
                return scheduled with { Ended = stopped };
            }
        }
        return scheduled;
    }

    /// <summary>How the first steps stop after the last one taken, <paramref name="took"/>: where it failed, or left an invariant broken; else null.</summary>
    private static Stopped? FirstStopped<TState>(Steps<TState> steps, Took took, Scheduled<TState> scheduled)
    {
        var number = scheduled.First.Count;
        var broken = steps.Invariants.FindIndex(invariant => !invariant.Holds(scheduled.State));
        if (took.Ending != Ended.Failed && broken < 0)
        {
            return null;
        }
        var why = took.Ending == Ended.Failed ? Stop.FirstFailed : Stop.FirstBroke;
        return new Stopped(why) { Number = number, Thrown = took.Thrown, Invariant = broken };
    }

    /// <summary>How far the first steps got, as a thread that took them says it: the step it's in, by its place among those drawn, -1 in the state's start, and those it took.</summary>
    private sealed class Taking
    {
        internal int Index { get; set; } = -1;

        internal List<Said> Said { get; } = [];

        /// <summary>The step at <paramref name="index"/> is the one being taken.</summary>
        internal void At(int index)
        {
            lock (this)
            {
                Index = index;
            }
        }

        /// <summary>A step was taken, as <paramref name="said"/> says it.</summary>
        internal void Took(Said said)
        {
            lock (this)
            {
                Said.Add(said);
            }
        }
    }

    /// <summary>
    /// Fails, with the interleaving, when the schedule <paramref name="result"/> of
    /// <paramref name="run"/> ended before every thread was done, left the state breaking an
    /// invariant, or gave answers no order of its steps, one at a time, gives: on the code, then on
    /// <paramref name="model"/> where there's one: true, where it doesn't fail.
    /// </summary>
    internal static bool Judged<TState>(Steps<TState> steps, Scheduled<TState> result, Threaded<TState> run, Steps<TState>? model = null)
    {
        if (result.Ended is { } ended)
        {
            throw Failed(steps, ended, run, result);
        }
        var broken = steps.Invariants.FindIndex(invariant => !invariant.Holds(result.State));
        if (broken >= 0)
        {
            var name = steps.Invariants[broken].Name;
            throw Traced($"invariant {Escaping.Quoted(name)} broke after the threads' steps", "invariant " + name, run, result);
        }
        if (NoOrder.Of(new Linearizer<TState>(steps, run, result)) is var (message, key))
        {
            throw Traced(message, key, run, result);
        }
        if (model is not null)
        {
            Follows(steps, model, result, run);
        }
        return true;
    }

    /// <summary>
    /// Fails, with the interleaving, when no order of the steps, one at a time on
    /// <paramref name="model"/>, the first ones first, ends each as it ended on the code. The
    /// threads' answers fit an order on the code by now, so where none on the model does, that
    /// order is where the two differ, on one thread.
    /// </summary>
    private static void Follows<TState>(Steps<TState> steps, Steps<TState> model, Scheduled<TState> result, Threaded<TState> run)
    {
        var linearizer = Linearizer<TState>.OnModel(model, run, result, [.. WithFirst(steps, result, run), .. result.Calls]);
        if (NoOrder.Of(linearizer) is var (message, _))
        {
            throw Traced(message, "not the model's", run, result);
        }
    }

    /// <summary>
    /// The first steps <paramref name="result"/>, a schedule of <paramref name="run"/>, took, as
    /// calls that ended before any thread's began: taken again on a new state for how each ended.
    /// </summary>
    private static List<Call> WithFirst<TState>(Steps<TState> steps, Scheduled<TState> result, Threaded<TState> run)
    {
        var (state, pool) = (steps.Start(), new Pool());
        return result.First.Select((index, place) =>
        {
            var start = 2 * (place - result.First.Count);
            var took = StepsTaken.Took(steps, run.First[index], state, pool);
            return new Call(Call.First, index + 1, start, took) { End = start + 1 };
        }).ToList();
    }

    /// <summary>What a schedule of <paramref name="run"/> that ended early fails with.</summary>
    private static Traced Failed<TState>(Steps<TState> steps, Stopped ended, Threaded<TState> run, Scheduled<TState> result) => ended.Why switch
    {
        Stop.Deadlock => Traced(ended.Message, "deadlock", run, result),
        Stop.Stuck => Traced(ended.Message, "stuck", run, result),
        Stop.Error => Traced(ended.Message, "error", run, result),
        Stop.Failed => Own(ended, $"step {ended.Number} of thread {ended.Thread + 1} failed: {run.Threads[ended.Thread][ended.Number - 1].Said.Shown.Flat}", run, result),
        Stop.SpawnFailed => Own(ended, $"{ended.Message} threw where no task holds what it throws, which ends a .NET process", run, result),
        Stop.FirstFailed => Own(ended, $"step {ended.Number} of the first steps failed: {run.First[result.First[ended.Number - 1]].Said.Shown.Flat}", run, result),
        _ => Traced(
            $"invariant {Escaping.Quoted(steps.Invariants[ended.Invariant].Name)} broke after step {ended.Number} of the first steps",
            "invariant " + steps.Invariants[ended.Invariant].Name,
            run,
            result),
    };

    /// <summary>A step's own failure, its message leading, then <paramref name="line"/> naming the step; keyed on the failure itself.</summary>
    private static Traced Own<TState>(Stopped ended, string line, Threaded<TState> run, Scheduled<TState> result) =>
        // a step's own failure, a spawn's or a first step's, is stopped with what it threw
        new(ended.Thrown!.Message + "\n" + line, Trace(run, result, null), ended.Thrown);

    /// <summary>A failure of proptastic's own judging, saying <paramref name="message"/>, keyed on <paramref name="key"/>.</summary>
    private static Traced Traced<TState>(string message, string key, Threaded<TState> run, Scheduled<TState> result) =>
        new(message, Trace(run, result, key));

    /// <summary>What <paramref name="result"/>, a schedule of <paramref name="run"/>, did, as a failure shows it.</summary>
    private static Trace Trace<TState>(Threaded<TState> run, Scheduled<TState> result, string? key) =>
        new([], null, Ending.Failed)
        {
            Threads = new Interleaving(
                result.Events,
                [.. result.FirstSaid],
                [.. run.Threads.Select(steps => (IReadOnlyList<Said>)[.. steps.Select(step => step.Said)])],
                key),
        };
}

/// <summary>
/// What the runs of a pass of steps on threads searched (decision 40), and what the pass claims of
/// it: <c>passed on 2 threads, 100 runs (every schedule with up to 2 preemptions: 4,812) · no
/// deadlock · each fits an order of its steps, one at a time</c>, then how sure it is of runs
/// drawn as these were.
/// </summary>
/// <param name="count">The threads each run was played on.</param>
/// <param name="invariants">The invariants the state the threads left held, by name.</param>
/// <param name="followed">Whether its steps followed a model (decision 209).</param>
internal sealed class Searched(int count, IReadOnlyList<string> invariants, bool followed = false) : IFollowed
{
    private readonly List<Explored> runs = [];

    /// <summary>What its claim's how sure counts: runs, each a sequence of steps for every thread.</summary>
    public Unit Unit => Unit.ThreadedRuns;

    /// <summary>Keeps the search of the run just counted.</summary>
    public void Counted()
    {
        lock (runs)
        {
            if (pending is { } run)
            {
                runs.Add(run);
                pending = null;
            }
        }
    }

    /// <summary>Never: a pass of steps on threads claims only what its runs searched.</summary>
    public Unmet? Floor(Seed seed, string? rerun) => null;

    /// <summary>The pass line, then how sure it is from the <paramref name="random"/> runs it passed.</summary>
    public string Claim(int random) => Claim() + HowSure.Told(random, Unit);

    /// <summary>Nothing: a pass's event says its runs by its unit.</summary>
    public void Said(JsonObject @event)
    {
    }

    /// <summary>The last run's search, until the run counts it: a try run again to check it's deterministic searches nothing the pass claims.</summary>
    private Explored? pending;

    /// <summary>One run's search, kept once the run counts it.</summary>
    internal void Add(Explored run)
    {
        lock (runs)
        {
            pending = run;
        }
    }

    /// <summary>How many runs it searched.</summary>
    internal int Ran
    {
        get
        {
            lock (runs)
            {
                return runs.Count;
            }
        }
    }

    /// <summary><c>every schedule with up to 2 preemptions: 4,812</c>, or where some runs were cut short, <c>every schedule with up to 2 preemptions on 97 runs, up to 1 on 3 runs: 7,700</c>.</summary>
    internal string Bounds
    {
        get
        {
            List<Explored> all;
            lock (runs)
            {
                all = [.. runs];
            }
            var byBound = all.GroupBy(run => run.Most ?? -1).ToDictionary(group => group.Key, group => group.Count());
            // The most preemptions first, then the runs that finished no bound.
            int[] order = [.. Enumerable.Range(0, OnThreads.MostPreemptions + 1).Reverse(), -1];
            var present = order.Where(byBound.ContainsKey).ToList();
            var parts = present.Select((bound, place) => Part(bound, byBound.Count == 1 ? null : byBound[bound], place == 0));
            return string.Join(", ", parts) + ": " + all.Sum(run => run.Schedules).ToString("N0", CultureInfo.InvariantCulture);
        }
    }

    /// <summary>One bound's share of the runs, <paramref name="runCount"/> of them where not every run had it, worded as the first part or a later one.</summary>
    private static string Part(int bound, int? runCount, bool first)
    {
        var onRuns = runCount is { } some ? " on " + Running.Run.Counted(some, "run", "runs") : "";
        if (bound < 0)
        {
            return $"the first {OnThreads.MostSchedules.ToString("N0", CultureInfo.InvariantCulture)} schedules{onRuns}";
        }
        var preemptions = bound == 1 ? "preemption" : "preemptions";
        return first ? $"every schedule with up to {bound} {preemptions}{onRuns}" : $"up to {bound}{onRuns}";
    }

    /// <summary>What the steps ran outside a schedule, each once, in the order met.</summary>
    private readonly List<string> outside = [];

    /// <summary>A schedule ran <paramref name="unswitched"/> outside it.</summary>
    internal void RanOutside(IReadOnlyList<string> unswitched)
    {
        lock (outside)
        {
            outside.AddRange(unswitched.Where(what => !outside.Contains(what)));
        }
    }

    /// <summary>
    /// <c>passed on 2 threads, 100 runs (…) · no deadlock · held "never overdrawn" · each fits an
    /// order of its steps, one at a time</c>, then what ran outside the schedules, so the pass
    /// claims nothing of it: <c>· outside the schedules: Parallel.ForAsync at Bank.cs:12</c>.
    /// </summary>
    internal string Claim()
    {
        var checks = new List<string> { "no deadlock" };
        if (invariants.Count > 0)
        {
            checks.Add("held " + string.Join(", ", invariants.Select(Escaping.Quoted)));
        }
        checks.Add("each fits an order of its steps, one at a time" + (followed ? ", on the code and on the model" : ""));
        lock (outside)
        {
            if (outside.Count > 0)
            {
                checks.Add("outside the schedules: " + string.Join(", ", outside));
            }
        }
        return $"passed on {Running.Run.Counted(count, "thread", "threads")}, {Running.Run.Counted(Ran, "run", "runs")} ({Bounds}) · {string.Join(" · ", checks)}";
    }
}
