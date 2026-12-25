using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using Proptastic.Running;

namespace Proptastic.Stateful;

/// <summary>
/// What a stateful test's run throws when it fails: the failure, its steps with it, which an
/// exception's text alone couldn't carry. Its message leads the failure: the invariant that broke,
/// or the step's own failure and the step under it.
/// </summary>
internal sealed class Traced(string lead, Trace trace, Exception? own = null) : Exception(lead, own)
{
    private string? lead;

    internal Trace Trace => trace;

    /// <summary>What leads the failure once it's shown: its message, then what a spec says only then, which runs TLC once.</summary>
    internal string Lead => lead ??= Message + (trace.More?.Invoke() ?? "");

    /// <summary>
    /// What keys the bug, so shrinking keeps it: the name of the invariant that broke; or, for a
    /// step's own failure, that failure's own fault.
    /// </summary>
    internal Fault Keyed(Assembly tests) =>
        trace.Threads?.Key is { } threads ? new Fault(typeof(Traced), threads, "")
        : trace.Invariant is { } invariant ? new Fault(typeof(Traced), "invariant " + invariant, "")
        : trace.Key is { } key ? new Fault(typeof(Traced), key, "")
        : InnerException is { } own and not HandleTypes and not Empty ? Fault.Of(own, tests)
        : new Fault(typeof(Traced), null, Fault.ShapeOf(Message));
}

/// <summary>What a run's play reaches next: a step to take, or none, as its precondition doesn't hold.</summary>
internal sealed record Reached<TState>(DrawnStep<TState>? Step);

/// <summary>
/// A run's steps as its play reaches them: drawn already, in order, or drawn from the try's source
/// as the play reaches each, on the state and the handles the steps before it left (decision 167).
/// Those it draws are spanned as steps drawn ahead are: the draw, the steps, and each step its
/// flag, its pick and its arguments; the draw's and the steps' spans are left open, so they end
/// where the run's choices do.
/// </summary>
internal sealed class Upcoming<TState>
{
    private readonly Script<TState> script;
    private readonly Steps<TState> steps;

    /// <summary>The next of the steps drawn ahead.</summary>
    private int place;

    internal Upcoming(Script<TState> script, Steps<TState> steps)
    {
        this.script = script;
        this.steps = steps;
        script.Lent?.Open(Label.Draw);
        script.Lent?.Open(Label.Steps);
    }

    /// <summary>The next step, on <paramref name="state"/> and the handles in <paramref name="pool"/>: null once the run's steps are done.</summary>
    internal Reached<TState>? Next(TState state, Pool pool) =>
        script.Lent is { } source ? Drawn(source, new StepDrawing(state, pool)) : Ahead(state);

    /// <summary>The next step drawn ahead, skipped when its precondition doesn't hold of <paramref name="state"/>.</summary>
    private Reached<TState>? Ahead(TState state)
    {
        if (place >= script.Steps.Count)
        {
            return null;
        }
        var drawn = script.Steps[place++];
        return new Reached<TState>(steps.Kinds[drawn.Kind].Allows(state) ? drawn : null);
    }

    /// <summary>
    /// The next step drawn from <paramref name="source"/> after the flag that says another, its
    /// precondition checked once it's picked, before its arguments: none once the flag says stop,
    /// or 50 are drawn.
    /// </summary>
    private Reached<TState>? Drawn(Source source, StepDrawing drawing)
    {
        var flag = source.Mark;
        if (script.Played >= Script<TState>.Most || !source.Flag(Script<TState>.Another))
        {
            return null;
        }
        script.Played++;
        var span = source.Open(Label.Step, flag);
        try
        {
            var kind = steps.Kinds[(int)source.Choice((ulong)(steps.Kinds.Count - 1))];
            return new Reached<TState>(kind.Allows((TState)drawing.State!) ? kind.Draw(source, drawing) : null);
        }
        finally
        {
            source.Close(span);
        }
    }
}

/// <summary>How a run of steps is played on a new state: each step taken, every invariant checked.</summary>
internal static class Play
{
    /// <summary>
    /// Takes <paramref name="script"/>'s steps on a new state, checking every invariant at the
    /// start and after each step taken, and drawing each as the run reaches it where the steps
    /// draw as the run goes. A step whose precondition doesn't hold, or whose handle isn't live,
    /// isn't taken. The run keeps its own handles, so a step's handles are its own run's values.
    /// The first invariant to break, or step to fail, ends the run, throwing its
    /// <see cref="Traced"/> failure: the check of a stateful test's property.
    /// </summary>
    internal static void Of<TState>(Steps<TState> steps, Script<TState> script)
    {
        var state = steps.Start();
        var pool = new Pool();
        var taken = new List<Said>();
        var upcoming = new Upcoming<TState>(script, steps);
        Watched(steps, state, taken, watching => watching.Start(state));
        Holding(steps, state, taken);
        while (upcoming.Next(state, pool) is { } reached)
        {
            if (reached.Step is not { } drawn || Took(drawn, state, pool, taken) is not { } kept)
            {
                continue;
            }
            taken.Add(drawn.Said.Keeping(kept));
            Watched(steps, state, taken, watching => watching.Step(state, taken, drawn));
            Holding(steps, state, taken);
        }
        Watched(steps, state, taken, watching => watching.End());
    }

    /// <summary>
    /// What <paramref name="check"/> says of the run so far, <paramref name="taken"/> reaching
    /// <paramref name="state"/>, from what watches the steps, as a spec they follow does: when the
    /// run left it, the run ends, its failure keyed on the spec.
    /// </summary>
    private static void Watched<TState>(Steps<TState> steps, TState state, List<Said> taken, Action<Watching<TState>> check)
    {
        if (steps.Watching is not { } watching)
        {
            return;
        }
        try
        {
            check(watching);
        }
        catch (Left left)
        {
            var through = left.Through ?? (taken.ToList(), Trace.StateText(state));
            var trace = new Trace(through.Taken, through.State, Ending.Spec) { Key = left.Key, More = left.More };
            throw new Traced(left.Message, trace);
        }
    }

    /// <summary>
    /// Takes <paramref name="drawn"/> on <paramref name="state"/>, with <paramref name="pool"/>
    /// the flow's: the handles it kept, or null when it wasn't taken, as one whose handle isn't
    /// live wasn't. Its own failure ends the run.
    /// </summary>
    private static List<KeptHandle>? Took<TState>(DrawnStep<TState> drawn, TState state, Pool pool, List<Said> taken)
    {
        var (kept, thrown) = pool.Taken(() => drawn.Take(state));
        if (thrown is null)
        {
            return kept;
        }
        if (Skips(thrown))
        {
            return null;
        }
        if (Assumptions.Of(thrown) is not null)
        {
            // a framework's assumption discards the whole try, as it does outside steps
            ExceptionDispatchInfo.Throw(thrown);
        }
        var ending = thrown is HandleTypes or Empty || Assertions.Failed(thrown) ? Ending.Failed : Ending.Threw;
        var trace = new Trace([.. taken, drawn.Said.Keeping(kept)], Trace.StateText(state), ending);
        var said = ending == Ending.Threw ? $"{thrown.GetType().Name}: {thrown.Message}" : thrown.Message;
        throw new Traced(said + "\n" + trace.Line, trace, thrown);
    }

    /// <summary>Whether <paramref name="thrown"/> skips the step: a handle that isn't live, or an assumption that doesn't hold.</summary>
    private static bool Skips(Exception thrown) => thrown is NotLive or Rejection { By: Rejection.Assumed };

    /// <summary>Each invariant, after <paramref name="taken"/>: the first that doesn't hold ends the run.</summary>
    private static void Holding<TState>(Steps<TState> steps, TState state, List<Said> taken)
    {
        var broken = steps.Invariants.FirstOrDefault(invariant => !invariant.Holds(state));
        if (broken.Holds is null)
        {
            return;
        }
        var trace = new Trace([.. taken], Trace.StateText(state), Ending.Broke, broken.Name);
        throw new Traced(Trace.Broke(broken.Name, taken), trace);
    }
}

/// <summary>Which exceptions are a test framework's failed assertion, so a step that throws one failed, and any other threw (the <c>threw</c> binding, E11).</summary>
internal static class Assertions
{
    /// <summary>The types, by name, that the test frameworks throw for a failed assertion: xUnit's, NUnit's, MSTest's and Shouldly's.</summary>
    private static readonly HashSet<string> Failures =
    [
        "Xunit.Sdk.XunitException",
        "NUnit.Framework.AssertionException",
        "Microsoft.VisualStudio.TestTools.UnitTesting.AssertFailedException",
        "Microsoft.VisualStudio.TestTools.UnitTesting.UnitTestAssertException",
        "Shouldly.ShouldAssertException",
    ];

    /// <summary>Whether <paramref name="thrown"/> is a failed assertion: one of those types, one made from them, or one marked as xUnit marks its own.</summary>
    internal static bool Failed(Exception thrown)
    {
        for (var type = thrown.GetType(); type is not null; type = type.BaseType)
        {
            if (Failures.Contains(type.FullName ?? ""))
            {
                return true;
            }
        }
        return thrown.GetType().GetInterfaces().Any(face => face.Name == "IAssertionException");
    }
}
