using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Proptastic.Running;
using Proptastic.Specs;
using Proptastic.Stateful;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Specs;

/// <summary>Following a spec with no graph, by TLC traces (decision 110): the runs' steps kept, and TLC judging them once they ran.</summary>
public partial class TracesTests
{
    /// <summary>Spec Counter: counts to <c>Max</c>, or back to 0, and keeps <c>Small</c>.</summary>
    internal const string CounterModule = """
        ---- MODULE Counter ----
        EXTENDS Naturals
        CONSTANT Max
        VARIABLE i
        Init == i = 0
        Increment == i < Max /\ i' = i + 1
        Reset == i' = 0
        Next == Increment \/ Reset
        Small == i <= Max
        ====
        """;

    internal const string CounterConfig = "CONSTANT Max = 1000000\nINIT Init\nNEXT Next\nINVARIANT Small\n";

    /// <summary>Spec Counter's module and config in a folder of their own, with no graph: the graph's path, where it would go.</summary>
    internal static string Ungraphed(string config = CounterConfig)
    {
        var folder = Directory.CreateTempSubdirectory("proptastic-traces-").FullName;
        File.WriteAllText(Path.Combine(folder, "Counter.tla"), CounterModule);
        File.WriteAllText(Path.Combine(folder, "Counter.cfg"), config);
        return Path.Combine(folder, "Counter.dot");
    }

    /// <summary>A counter that increments as <paramref name="increment"/> says and resets.</summary>
    internal static Steps<Count> Counter(Action<Count>? increment = null, int start = 0) =>
        Steps(() => new Count { Value = start })
            .Step("increment", increment ?? (count => count.Value++))
            .Step("reset", count => count.Value = 0);

    internal static Spec<Count> Counted(string graph) => Spec("Counter", (Count count) => new { i = count.Value }, _ => true, graph);

    /// <summary>What following <paramref name="spec"/> with <paramref name="stateful"/>, seeded 0x5eed, printed; it throws where it fails.</summary>
    internal static string Followed(StatefulProperty<Count> stateful, Spec<Count> spec, string test = "Followed")
    {
        using var @out = new StringWriter();
        using (Printed.To(@out, TextWriter.Null))
        {
            stateful.Seed(0x5eed).Follows(spec, test);
        }
        return @out.ToString().ReplaceLineEndings("\n");
    }

    private static string Failure(StatefulProperty<Count> stateful, Spec<Count> spec) =>
        Assert.Throws<PropertyFailedException>(() => Followed(stateful, spec)).Message.ReplaceLineEndings("\n");

    /// <summary>Spec Counter's runs being followed by TLC traces, none set to judge them; a negative count is past TLC's integers.</summary>
    private static SpecTraces<Count> Tracing(string graph) =>
        Assert.IsType<SpecTraces<Count>>(ForAll(Counter()).Route(Spec("Counter", (Count count) => new { i = count.Value < 0 ? 1L << 31 : count.Value }, _ => true, graph), "/"));

    private static DrawnStep<Count> Drawn(string name, params object?[] arguments) =>
        new(0, new StepName(name).Later(arguments), _ => { }) { Name = name, Arguments = arguments };

    [Fact]
    public void Without_a_graph_the_steps_are_kept_and_without_TLC_the_pass_says_they_werent_checked()
    {
        var lines = Followed(ForAll(Counter()).Tries(20), Counted(Ungraphed())).TrimEnd('\n').Split('\n');
        var claim = Claim().Match(lines[0]);
        Assert.True(claim.Success, lines[0]);
        Assert.True(int.Parse(claim.Groups["distinct"].Value, System.Globalization.NumberStyles.AllowThousands, System.Globalization.CultureInfo.InvariantCulture)
            < int.Parse(claim.Groups["steps"].Value, System.Globalization.NumberStyles.AllowThousands, System.Globalization.CultureInfo.InvariantCulture));
        Assert.StartsWith("  how sure: 0 of 20 runs failed", lines[1], StringComparison.Ordinal);
        Assert.Equal("! the steps weren't checked: set PROPTASTIC_TLC to TLC's tla2tools.jar", lines[^1]);
    }

    [Fact]
    public void The_state_must_give_every_spec_variable_and_only_those()
    {
        var graph = Ungraphed();
        Assert.StartsWith(
            "proptastic: spec Counter has no graph, so TLC judges each step from the whole state, and the state doesn't give its variable i\n",
            Failure(ForAll(Counter()), Spec("Counter", (Count count) => new { j = count.Value }, _ => true, graph)),
            StringComparison.Ordinal);
        Assert.Contains(", and j isn't one of its variables\n", Failure(ForAll(Counter()), Spec("Counter", (Count count) => new { i = count.Value, j = count.Value }, _ => true, graph)), StringComparison.Ordinal);
        Assert.StartsWith("proptastic: Spec(…)'s variables are an object or a map", Failure(ForAll(Counter()), Spec("Counter", (Count count) => new[] { count.Value }, _ => true, graph)), StringComparison.Ordinal);
    }

    [Fact]
    public void An_action_that_never_comes_up_still_fails()
    {
        var rising = Steps(() => new Count()).Step("increment", count => count.Value++);
        Assert.StartsWith(
            "spec Counter's action Reset never came up in 1,000 runs (seed 0x5eed), so following it",
            Failure(ForAll(rising), Counted(Ungraphed())),
            StringComparison.Ordinal);
    }

    [Fact]
    public void A_spec_that_cant_be_followed_is_refused()
    {
        Assert.Equal("proptastic: spec Counter has no action Expire: it has Increment, Reset", Failure(ForAll(Counter()).Unreachable("Expire", "no clock"), Counted(Ungraphed())));
        var graph = Ungraphed("SPECIFICATION Spec\n");
        Assert.Equal(
            $"proptastic: {Path.ChangeExtension(graph, ".tla")} can't be followed: the config names a SPECIFICATION: name its INIT and NEXT instead, which proptastic can add a history variable to",
            Failure(ForAll(Counter()), Counted(graph)));
        var unconfigured = Ungraphed();
        File.Delete(Path.ChangeExtension(unconfigured, ".cfg"));
        Assert.StartsWith("proptastic: couldn't read spec Counter's graph", Failure(ForAll(Counter()), Counted(unconfigured)), StringComparison.Ordinal);
    }

    [Fact]
    public void A_state_or_a_step_past_TLCs_integers_leaves_the_model()
    {
        var following = Tracing(Ungraphed());
        var watching = following.Watching;
        watching.Start(new Count());
        watching.Step(new Count { Value = 1 }, [], Drawn("increment"));
        watching.Step(new Count { Value = 2 }, [], Drawn("increment", 1L << 31));
        watching.Step(new Count(), [], Drawn("reset"));
        following.Counted();
        watching.Start(new Count { Value = -1 });
        watching.Step(new Count(), [], Drawn("reset"));
        following.Counted();
        Assert.Contains(" on 2 runs (TLC traces: 1 steps, 1 distinct) · actions Increment 1 · Reset 0 · left the model 75%", following.Claim(0), StringComparison.Ordinal);
        Assert.True(SpecTraces<Count>.Beyond(new Tla.Number("2147483648")));
        Assert.False(SpecTraces<Count>.Beyond(new Tla.Number("-2147483648")));
        Assert.True(SpecTraces<Count>.Beyond(new Tla.Map([("2147483648", new Tla.Number("1"))])));
        Assert.True(SpecTraces<Count>.Beyond(new Tla.SetOf([new Tla.Seq([new Tla.Number("9999999999")])])));
        Assert.False(SpecTraces<Count>.Beyond(new Tla.Map([("A", new Tla.Text("9999999999"))])));
        Assert.False(following.FailedLater());
    }

    [Fact]
    public void A_steps_verdict_is_TLCs_where_it_printed_one()
    {
        TracedStep[] judged = [new(1, 0, 0), new(1, 1, 2), new(2, 1, 3)];
        var verdicts = TlcTraces.Verdicts("x\n<<\"proptastic\", 2, \"not\">>\n<<\"proptastic\", 3, \"unchanged\">>\n<<\"proptastic\", 9, \"not\">>\n", judged);
        Assert.Equal([TlcVerdict.Taken, TlcVerdict.NotAllowed, TlcVerdict.Unchanged], judged.Select(step => verdicts[step]));
    }

    [Fact]
    public void The_module_TLC_judges_holds_the_steps_as_data()
    {
        var spec = new TracedSpec(new SpecFiles("Counter", Path.GetDirectoryName(Ungraphed())!), CounterModule);
        var steps = new TracedSteps();
        var zero = steps.State(new Dictionary<string, Tla> { ["i"] = new Tla.Number("0") });
        var one = steps.State(new Dictionary<string, Tla> { ["i"] = new Tla.Number("1") });
        var increment = steps.Last(new Tla.Seq([new Tla.Text("Increment")]));
        var module = new TlcTraces(spec).Module("CounterTraced", steps, [TracedStep.Start(zero), new(zero, increment, one)]);
        Assert.StartsWith(
            "---- MODULE CounterTraced ----\n\\* Written by proptastic: steps a property's runs took, each judged by spec Counter.\nEXTENDS CounterFollowed, TLC\n\nVARIABLE traced\n\n"
            + "TracedStates == <<\n  [i |-> 0],\n  [i |-> 1]\n>>\n\nTracedLasts == <<<<\"Increment\">>>>\n\nTracedSteps == <<<<1, 0, 0>>, <<1, 1, 2>>>>\n\n",
            module,
            StringComparison.Ordinal);
        Assert.Contains("verdict == IF step[2] = 0 THEN IF FollowedInit THEN \"taken\" ELSE \"not\"\n", module, StringComparison.Ordinal);
        Assert.Contains("TracedNext == UNCHANGED <<traced, last, i>> /\\ TracedJudged\n====\n", module, StringComparison.Ordinal);
        Assert.Equal("Increment", TracedSteps.Action(steps.LastAt(increment)));
        Assert.Equal("", TracedSteps.Action(new Tla.Text("x")));
    }

    [Fact]
    public void The_states_TLC_says_the_spec_allows_are_read_each_once()
    {
        var allowed = TracedJudge.Allowed("<<\"proptastic allowed\", [i |-> 1]>>\n<<\"proptastic allowed\", [i |-> 1]>>\n<<\"proptastic allowed\", <<\n<<\"proptastic allowed\", [i |-> 2]>>\n");
        Assert.Equal(["1", "2"], allowed.Select(state => state["i"].Plainly));
    }

    [GeneratedRegex("^followed spec Counter sha256:[0-9a-f]{8} on 20 runs \\(TLC traces: (?<steps>[0-9,]+) steps, (?<distinct>[0-9,]+) distinct\\) · actions Increment [0-9,]+ · Reset [0-9,]+ · left the model 0%$")]
    private static partial Regex Claim();
}
