using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Proptastic.Running;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Specs;

/// <summary>A count a counter's steps change.</summary>
public sealed class Count
{
    public int Value { get; set; }

    public override string ToString() => Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
}

/// <summary><c>Follows(Spec(…))</c>: each step a run takes must be one the spec's graph allows, and a pass says what it followed (decisions 34 and 37).</summary>
public class SpecTests
{
    private const string CounterGraph = "Fixtures/models/tla/Counter.dot";

    private static string Kept => Settings.Said("PROPTASTIC_DIR")!;

    /// <summary>A counter that increments by <paramref name="by"/> and resets, as spec Counter's steps do when it's 1.</summary>
    private static Steps<Count> Counter(int by = 1, int start = 0) =>
        Steps(() => new Count { Value = start })
            .Step("increment", count => count.Value += by)
            .Step("reset", count => count.Value = 0);

    /// <summary>Spec Counter, the state its count <c>i</c>, within the model up to <paramref name="most"/>.</summary>
    private static Spec<Count> Counted(int most = 8, string? graph = CounterGraph) =>
        Spec("Counter", (Count count) => new Dictionary<string, int> { ["i"] = count.Value }, count => count.Value <= most, graph);

    /// <summary>What following <paramref name="spec"/> with <paramref name="stateful"/>, seeded 0x5eed, printed; it throws where it fails.</summary>
    private static string Followed(StatefulProperty<Count> stateful, Spec<Count>? spec = null, string test = "Followed")
    {
        using var @out = new StringWriter();
        using (Printed.To(@out, TextWriter.Null))
        {
            stateful.Seed(0x5eed).Follows(spec ?? Counted(), test);
        }
        return @out.ToString().ReplaceLineEndings("\n");
    }

    private static string Failure(StatefulProperty<Count> stateful, Spec<Count>? spec = null) =>
        Assert.Throws<PropertyFailedException>(() => Followed(stateful, spec)).Message.ReplaceLineEndings("\n");

    [Fact]
    public void A_pass_says_what_it_followed_how_often_each_action_came_up_and_how_sure()
    {
        var lines = Followed(ForAll(Counter()).Tries(20)).Split('\n');
        Assert.StartsWith("followed spec Counter sha256:989bea44 on 20 runs (TLC: 10 states, ", lines[0], StringComparison.Ordinal);
        Assert.Contains(" of 19 edges reached) · actions Increment ", lines[0], StringComparison.Ordinal);
        Assert.Contains(" · Reset ", lines[0], StringComparison.Ordinal);
        Assert.EndsWith(" · left the model 4%", lines[0], StringComparison.Ordinal);
        Assert.Equal("  how sure: 0 of 20 runs failed, so under 14% of runs drawn this way fail it (95% confidence)", lines[1]);
    }

    [Fact]
    public void A_step_the_spec_doesnt_take_fails_shrunk_saying_what_differs()
    {
        var failure = Failure(ForAll(Counter(by: 2)));
        Assert.StartsWith(
            "does not follow spec Counter sha256:989bea44 (TLA+)\nstep 1 is not one spec Counter allows: increment()\n  allowed i = 1\n  did     i = 2\n  differs i 1 → 2\n\n",
            failure,
            StringComparison.Ordinal);
        Assert.Contains("  shrunk steps: 1. increment()    ← 2\n", failure, StringComparison.Ordinal);
    }

    [Fact]
    public void Every_state_goes_with_a_followed_spec()
    {
        Assert.StartsWith(
            "does not follow spec Counter sha256:989bea44 (TLA+)\nstep 1 is not one spec Counter allows: increment()\n",
            Failure(ForAll(Counter(by: 2)).InEveryState(count => count.Value)),
            StringComparison.Ordinal);
        Assert.StartsWith(
            "Followed failed: the 50 steps a run may take didn't reach every state\n",
            Failure(ForAll(Counter()).InEveryState(count => count.Value)),
            StringComparison.Ordinal);
    }

    [Fact]
    public void A_step_that_changes_nothing_fails_where_the_spec_has_such_a_step()
    {
        Assert.StartsWith(
            "does not follow spec Counter sha256:989bea44 (TLA+)\nstep 1 is not one spec Counter allows: increment()\n  allowed i = 1\n  did     i = 0\n  differs i 1 → 0\n\n",
            Failure(ForAll(Counter(by: 0))),
            StringComparison.Ordinal);
    }

    [Fact]
    public void A_step_the_spec_has_none_of_passes_when_it_changes_nothing_and_fails_when_it_does()
    {
        Followed(ForAll(Counter().Step("peek", _ => { })).Tries(20));
        var failure = Failure(ForAll(Counter().Step("decrement", count => count.Value--)));
        Assert.Contains("step 1 is not one spec Counter allows: decrement()\n", failure, StringComparison.Ordinal);
        Assert.Contains("  allowed nothing: the spec has no such step here\n  did     i = -1\n  changed i 0 → -1\n\n", failure, StringComparison.Ordinal);
    }

    [Fact]
    public void A_run_must_start_from_an_initial_state() =>
        Assert.StartsWith("the state steps start from, {i=3}, isn't one of spec Counter's initial states\n", Failure(ForAll(Counter(start: 3))), StringComparison.Ordinal);

    [Fact]
    public void A_state_outside_the_model_is_counted_and_the_rest_of_its_run_not_checked()
    {
        var claim = Followed(ForAll(Counter()).Tries(20).Unreachable("Increment", "past the model"), Counted(most: 0));
        Assert.Contains(" · left the model ", claim, StringComparison.Ordinal);
        Assert.EndsWith("\n! most steps left the model: widen the constants TLC checked, or draw steps within them\n", claim, StringComparison.Ordinal);
        var outside = ForAll(Counter(start: 9)).Tries(5).Unreachable("Increment", "out").Unreachable("Reset", "out");
        Assert.Contains(" · left the model 100%\n", Followed(outside, test: "Outside"), StringComparison.Ordinal);
    }

    [Fact]
    public void An_action_that_never_came_up_fails_a_pass_saying_how_to_see_it_again()
    {
        var increments = Steps(() => new Count()).Step("increment", count => count.Value++);
        Assert.Equal(
            "spec Counter's action Reset never came up in 5 runs (seed 0x5eed), so following it said nothing of that step: "
            + "widen the steps, or say why it can't with .Unreachable(\"Reset\", \"…\")",
            Failure(ForAll(increments).Tries(5)));
    }

    [Fact]
    public void An_unreachable_action_is_said_why_and_fails_when_it_comes_up()
    {
        var increments = Steps(() => new Count()).Step("increment", count => count.Value++);
        Assert.Contains(" · Reset unreachable (nothing resets) · ", Followed(ForAll(increments).Tries(5).Unreachable("Reset", "nothing resets")), StringComparison.Ordinal);
        var failure = Failure(ForAll(Counter()).Tries(20).Unreachable("Reset", "nothing resets"));
        Assert.StartsWith("spec Counter's action Reset came up ", failure, StringComparison.Ordinal);
        Assert.EndsWith(" (seed 0x5eed), but .Unreachable said: nothing resets", failure, StringComparison.Ordinal);
    }

    [Fact]
    public void A_spec_that_cant_be_followed_is_refused()
    {
        Assert.Equal("proptastic: spec Counter has no action Expire: it has Increment, Reset", Failure(ForAll(Counter()).Unreachable("Expire", "no clock")));
        var missing = Failure(ForAll(Counter()), Counted(graph: "nowhere/Counter.dot"));
        Assert.StartsWith("proptastic: couldn't read spec Counter's graph ", missing, StringComparison.Ordinal);
        Assert.EndsWith("Counter.dot: run TLC with -dump dot,actionlabels", missing, StringComparison.Ordinal);
    }

    [Fact]
    public void The_spec_is_where_the_settings_say_models_are()
    {
        var named = Spec("Counter", (Count count) => new { i = count.Value }, count => count.Value <= 8);
        using (Settings.Within(new Dictionary<string, string> { ["PROPTASTIC_DIR"] = Kept, ["PROPTASTIC_MODELS"] = "Fixtures/models" }))
        {
            Assert.StartsWith("followed spec Counter ", Followed(ForAll(Counter()).Tries(20), named), StringComparison.Ordinal);
        }
        Assert.Contains($"models{Path.DirectorySeparatorChar}tla{Path.DirectorySeparatorChar}Counter.dot: run TLC", Failure(ForAll(Counter()), named), StringComparison.Ordinal);
    }

    [Fact]
    public void Variables_that_arent_an_object_or_a_map_fail_the_run()
    {
        var listed = Spec("Counter", (Count count) => new[] { count.Value }, _ => true, CounterGraph);
        Assert.StartsWith(
            "proptastic: Spec(…)'s variables are an object or a map of each variable's value, and they gave [0]\n",
            Failure(ForAll(Counter()), listed),
            StringComparison.Ordinal);
    }

    [Fact]
    public void A_failure_says_which_invariants_it_could_check_once_shown()
    {
        var desk = Steps(() => new Dictionary<string, int> { ["position"] = 80, ["reserved"] = 0 })
            .Step("reserve", Elements("A"), (state, _) => state["reserved"] += 30);
        var reserve = Spec("Reserve", (Dictionary<string, int> state) => state, _ => true, "Fixtures/models/tla/Reserve.dot");
        var failure = Assert.Throws<PropertyFailedException>(() => ForAll(desk).Seed(0x5eed).Follows(reserve)).Message.ReplaceLineEndings("\n");
        Assert.StartsWith(
            "does not follow spec Reserve 1 (TLA+)\nstep 1 is not one spec Reserve allows: reserve(\"A\")\n  allowed position = 80, reserved = 15\n"
            + "  did     position = 80, reserved = 30\n  differs reserved 15 → 30\n  invariants Within, Accounted not checked: the steps don't name status, which TLC needs\n\n",
            failure,
            StringComparison.Ordinal);
    }

    [Fact]
    public void A_pass_writes_the_spec_and_its_actions_in_its_event()
    {
        Followed(ForAll(Counter()).Tries(20));
        var @event = JsonNode.Parse(File.ReadAllText(Assert.Single(Directory.GetFiles(Path.Combine(Kept, "events")))))!;
        var model = @event["model"]!;
        Assert.Equal(("Counter", "sha256:989bea44", "TLA+"), ((string?)model["name"], (string?)model["version"], (string?)model["kind"]));
        Assert.Empty(model["proved"]!.AsArray());
        Assert.Equal(["Increment", "Reset"], @event["outcomes"]!.AsArray().Select(outcome => (string?)outcome!["name"]));
        Assert.Equal("runs", (string?)@event["howSure"]?["unit"]);
    }
}
