using System.Collections.Generic;
using System.Text.RegularExpressions;
using static Proptastic.Report.Colour;

namespace Proptastic.Report;

/// <summary>
/// The lines proptastic prints, each shape as <see cref="Colour"/> paints it. A line of no shape
/// here, such as a check's own message, is left as it is.
/// </summary>
internal static partial class Shapes
{
    /// <summary>A shape, and how its groups are painted: each group's name, then its code.</summary>
    private sealed record Shape(Regex Pattern, string[] Paints);

    /// <summary>The lines that aren't facts, in the order they're tried.</summary>
    private static readonly IReadOnlyList<Shape> Lines =
    [
        new(Header(), ["test", Bold, "failed", Red, "seed", Cyan]),
        new(Verdict(), ["verdict", Red, "name", Bold, "version", Cyan]),
        new(Followed(), ["followed", Green, "name", Bold, "version", Cyan]),
        new(PassedOnThreads(), ["passed", Green, "threads", Bold, "searched", Bold]),
        new(HowSure(), ["key", Dim, "bound", Bold]),
        new(Why(), ["key", Dim, "guide", Cyan]),
        new(Explained(), ["key", Dim]),
        new(Invariant(), ["name", Bold, "broke", Red]),
        new(StepFailed(), ["failed", Red]),
        new(Deadlock(), ["deadlock", Red]),
        new(NoOrder(), ["noOrder", Red]),
        new(OrderLine(), ["key", Dim]),
        new(AllowedOrDid(), ["key", Dim]),
        new(Keeps(), ["keeps", Green, "word", Dim, "names", Bold]),
        new(Breaks(), ["breaks", Red, "word", Dim, "name", Bold]),
        new(Unchecked(), ["key", Dim, "names", Bold, "unchecked", Amber]),
        new(Warning(), ["warning", Amber]),
        new(Exhaustible(), ["test", Bold, "passed", Green, "hint", Dim, "word", Cyan, "rest", Dim]),
    ];

    /// <summary>A fact under the header: <c>shrunk counterexample: xs = [0, 0]</c>, keys right-aligned.</summary>
    [GeneratedRegex("^(?<indent> {2,})(?<key>shrunk counterexample|counterexample|pin it|replay|rerun|shrunk steps|saved|failed at):(?<value>.*)$")]
    internal static partial Regex Fact();

    /// <summary>A value and the comment after it: <c>order = new Order(0, 1, 1)  // Order(…)</c>.</summary>
    [GeneratedRegex("^(?<value>.*?)(?<comment>  // .*)$")]
    internal static partial Regex Comment();

    /// <summary>A line of any shape this knows, painted; any other as it is.</summary>
    internal static string Line(string line)
    {
        if (Differs().Match(line) is { Success: true } differs)
        {
            return "  " + Code(Dim, differs.Groups["key"].Value) + " " + Changes(differs.Groups["changes"].Value);
        }
        foreach (var shape in Lines)
        {
            if (shape.Pattern.Match(line) is { Success: true } matched)
            {
                return Painted(matched, shape.Paints);
            }
        }
        return line;
    }

    /// <summary>A line under <c>shrunk steps:</c>: a step, its number dim, the step bold, the state dim; on threads, the columns' headings bold, and a lock's event dim and its name bold.</summary>
    internal static string Step(string line)
    {
        if (StepLine().Match(line) is { Success: true } step)
        {
            return Painted(step, "number", Dim, "step", Bold, "state", Dim);
        }
        if (Columns().IsMatch(line))
        {
            return Column().Replace(line, heading => Code(Bold, heading.Value));
        }
        return LockEvent().Match(line) is { Success: true } lockEvent ? Painted(lockEvent, "event", Dim, "lock", Bold) : line;
    }

    /// <summary>Each change, its variable amber: what to look at first.</summary>
    private static string Changes(string changes)
    {
        var painted = new List<string>();
        foreach (var change in changes.Split(" · "))
        {
            painted.Add(Change().Match(change) is { Success: true } parts ? Painted(parts, "variable", Amber) : change);
        }
        return string.Join(" · ", painted);
    }

    /// <summary><c>Sort_keeps_size failed after 2 tries (seed 0x1ba2e4772f7cf8cc)</c>, or on an example, its saved counterexample, a replay token's input, or a try that then passed.</summary>
    [GeneratedRegex(@"^(?<test>\S.*?) (?<failed>failed) (?:after [\d,]+ tr(?:y|ies)|on example .+?|on the replayed input|on its saved counterexample.*?|on try [\d,]+, then .+?)(?: \(seed (?<seed>0x[0-9a-f]+)\))?$")]
    private static partial Regex Header();

    /// <summary><c>does not follow model Trading.reserve 0.1.0 (Lean)</c>.</summary>
    [GeneratedRegex(@"^(?<verdict>does not follow) (?:model|spec) (?<name>\S+)(?: (?<version>(?:graph )?\S+))? \([^)]*\)$")]
    private static partial Regex Verdict();

    /// <summary><c>followed spec Reserve sha256:a125e337 on 100 runs (TLC: …) · actions …</c>.</summary>
    [GeneratedRegex(@"^(?<followed>followed) (?:model|spec) (?<name>\S+)(?: (?<version>(?:graph )?\S+))? on [\d,]+ (?:tr(?:y|ies)|runs?) .*$")]
    private static partial Regex Followed();

    /// <summary><c>passed on 2 threads, 100 runs (every schedule with up to 2 preemptions: 4,812) · …</c>.</summary>
    [GeneratedRegex(@"^(?<passed>passed) on (?<threads>[\d,]+ threads?), [\d,]+ runs? \((?<searched>.*?)\) · .*$")]
    private static partial Regex PassedOnThreads();

    /// <summary><c>how sure: 0 of 100 tries failed, so under 3% of inputs drawn this way fail it …</c>.</summary>
    [GeneratedRegex(@"^  (?<key>how sure:) 0 of .*? so under (?<bound>[\d.]+%) .*$")]
    private static partial Regex HowSure();

    /// <summary><c>why: https://…</c>, under the first <c>how sure:</c> line in a run.</summary>
    [GeneratedRegex(@"^ +(?<key>why:) (?<guide>\S+)$")]
    private static partial Regex Why();

    /// <summary><c>the bound: if 2.95% of inputs …</c>: a fact of the long form under <c>how sure:</c>.</summary>
    [GeneratedRegex("^    (?<key>the tries:|the runs:|the schedules:|the bound:|drawn this way:|edge cases:|shrinking:) .*$")]
    private static partial Regex Explained();

    /// <summary><c>invariant "no balance goes below zero" broke after step 3: …</c>.</summary>
    [GeneratedRegex("^invariant (?<name>\".*\") (?<broke>broke) (?:after step \\d+|after the threads' steps|at the start).*$")]
    private static partial Regex Invariant();

    /// <summary><c>step 3 failed: withdraw("alice", 1)</c>, <c>step 1 of thread 2 failed</c>, or threw.</summary>
    [GeneratedRegex(@"^step \d+(?: of thread \d+)? (?<failed>failed|threw): .*$")]
    private static partial Regex StepFailed();

    /// <summary><c>deadlock: thread 1 holds "London", waits for "NewYork"; …</c>.</summary>
    [GeneratedRegex("^(?<deadlock>deadlock): .*$")]
    private static partial Regex Deadlock();

    /// <summary><c>no order of the threads' steps, one at a time, gives what they saw</c>.</summary>
    [GeneratedRegex("^(?<noOrder>no order) of the threads' steps, .*$")]
    private static partial Regex NoOrder();

    /// <summary><c>they saw: …</c>, <c>one at a time: …</c> and <c>the threads left: …</c>.</summary>
    [GeneratedRegex("^  (?<key>they saw:|one at a time:|the threads left:) .*$")]
    private static partial Regex OrderLine();

    /// <summary><c>thread 1   thread 2</c>: the interleaving's column headings.</summary>
    [GeneratedRegex(@"^ *thread \d+(?: +thread \d+)*$")]
    private static partial Regex Columns();

    /// <summary><c>thread 1</c>, one column's heading.</summary>
    [GeneratedRegex(@"thread \d+")]
    private static partial Regex Column();

    /// <summary><c>locks "London"</c>, <c>unlocks …</c>, <c>waits for …</c>, or <c>locks and unlocks "London"</c>; or the same without the name.</summary>
    [GeneratedRegex("^(?<indent> *)(?<event>locks and unlocks|locks|unlocks|waits for)(?: (?<lock>\"(?>(?:[^\"\\\\]|\\\\.)*)\"))?$")]
    private static partial Regex LockEvent();

    /// <summary><c>allowed position = 80, …</c> and <c>did position = 80, …</c>.</summary>
    [GeneratedRegex("^  (?<key>allowed|did) .*$")]
    private static partial Regex AllowedOrDid();

    /// <summary><c>differs reserved 15 → 30 · status[B] rejected → approved</c>, or <c>changed …</c>.</summary>
    [GeneratedRegex("^  (?<key>differs|changed) (?<changes>.+)$")]
    private static partial Regex Differs();

    /// <summary><c>status[B] rejected → approved</c>: one change, the variable first.</summary>
    [GeneratedRegex(@"^(?<variable>\S+)(?<values> .*)$")]
    private static partial Regex Change();

    /// <summary><c>keeps   invariants Within, Accounted</c>.</summary>
    [GeneratedRegex("^  (?<keeps>keeps) {3}(?<word>invariants?) (?<names>.+)$")]
    private static partial Regex Keeps();

    /// <summary><c>breaks  invariant Within: position &lt;= Limit, …</c>.</summary>
    [GeneratedRegex(@"^  (?<breaks>breaks) {2}(?<word>invariant) (?<name>\w+)(?:: .*)?$")]
    private static partial Regex Breaks();

    /// <summary><c>invariants Within, Accounted not checked: set PROPTASTIC_TLC to …</c>.</summary>
    [GeneratedRegex("^  (?<key>invariants) (?<names>.+?) (?<unchecked>not checked): .*$")]
    private static partial Regex Unchecked();

    /// <summary><c>! most steps left the model: …</c>, or <c>  ! flaky: …</c> under a header.</summary>
    [GeneratedRegex("^(?<indent>(?:  )?)(?<warning>! .*)$")]
    private static partial Regex Warning();

    /// <summary><c>Fee passed 100 tries · this draws 40 ways: .Exhaustively() checks them all</c>.</summary>
    [GeneratedRegex(@"^(?<test>\S+) (?<passed>passed) [\d,]+ tr(?:y|ies) · (?<hint>this draws [\d,]+ ways?:) (?<word>\.Exhaustively\(\)) (?<rest>checks them all)$")]
    private static partial Regex Exhaustible();

    /// <summary><c>2. reserve("B")    ← position 80, …</c>: a shrunk step, and the state after the last.</summary>
    [GeneratedRegex(@"^(?<indent> *)(?<number>\d+\.) (?<step>.*?)(?<state> +← .*)?$")]
    private static partial Regex StepLine();
}
