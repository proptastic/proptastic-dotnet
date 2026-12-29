using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Proptastic.Modelling;
using Proptastic.Specs;
using Proptastic.Stateful;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Specs;

/// <summary>A spec's parts: its graph, its config, its invariants, and what a run following it does at each step.</summary>
public class SpecPartsTests
{
    private static readonly string Project = Path.GetFullPath(Path.Combine(Here(), "..", ".."));

    private static readonly string Fixtures = Path.Combine(Project, "Fixtures", "models", "tla");

    private static string Here([System.Runtime.CompilerServices.CallerFilePath] string file = "") => file;

    private static Dictionary<string, Tla> State(params (string Name, int Value)[] variables) =>
        variables.ToDictionary(variable => variable.Name, variable => (Tla)new Tla.Number(variable.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)));

    /// <summary>Spec <paramref name="name"/>'s runs being followed, its graph in the fixtures, the state its variables as they are.</summary>
    private static SpecFollowing<Dictionary<string, int>> Following(string name, Func<Dictionary<string, int>, bool>? within = null, StatefulProperty<Dictionary<string, int>>? stateful = null)
    {
        var spec = Spec(name, (Dictionary<string, int> state) => state, within ?? (_ => true), $"Fixtures/models/tla/{name}.dot");
        stateful ??= ForAll(Steps(() => new Dictionary<string, int>()).Step("noop", _ => { }));
        return (SpecFollowing<Dictionary<string, int>>)stateful.Route(spec, Project);
    }

    private static DrawnStep<Dictionary<string, int>> Drawn(string name, params object?[] arguments) =>
        new(0, new StepName(name).Later(arguments), _ => { }) { Name = name, Arguments = arguments };

    [Fact]
    public void A_graph_is_its_states_their_initial_ones_and_each_actions_edges()
    {
        var graph = Graph.Read("Counter", Path.Combine(Fixtures, "Counter.dot"));
        Assert.Equal(10, graph.States.Count);
        Assert.Equal(19, graph.Edges);
        Assert.Equal(["Increment", "Reset"], graph.Actions.Order(StringComparer.Ordinal));
        var initial = graph.States[Assert.Single(graph.Initial)];
        Assert.Equal(new Tla.Number("0"), initial["i"]);
        Assert.Equal(["i", "last"], graph.Variables);
    }

    [Fact]
    public void A_graph_with_no_last_is_refused()
    {
        var refused = Assert.Throws<ModelFailure>(() => Graph.Of("Plain", "1 [label=\"/\\\\ i = 0\",style = filled]\n"));
        Assert.StartsWith("proptastic: spec Plain's graph has no `last` history variable", refused.Message, StringComparison.Ordinal);
        Assert.Equal("a\nb\"\\", Graph.Unescaped("a\\nb\\\"\\\\"));
    }

    [Fact]
    public void A_specs_version_is_its_comment_else_a_hash_of_its_modules_and_config()
    {
        Assert.Equal("1", new SpecFiles("Reserve", Fixtures).Version(Path.Combine(Fixtures, "Reserve.dot")));
        Assert.Equal("sha256:989bea44", new SpecFiles("Counter", Fixtures).Version(Path.Combine(Fixtures, "Counter.dot")));
        Assert.StartsWith("graph sha256:", new SpecFiles("Nowhere", Fixtures).Version(Path.Combine(Fixtures, "Counter.dot")), StringComparison.Ordinal);
        Assert.Equal([Path.Combine(Fixtures, "Reserve.tla"), Path.Combine(Fixtures, "Desk.tla")], new SpecFiles("Reserve", Fixtures).Modules());
    }

    [Fact]
    public void A_config_says_its_constants_model_values_invariants_and_variables()
    {
        var config = new SpecConfig(new SpecFiles("Reserve", Fixtures));
        Assert.Equal(["Within", "Accounted"], config.Invariants);
        Assert.Equal(["Orders", "Quantity", "Start", "Limit", "Crashes", "Leases"], config.Values.Select(one => one.Name));
        Assert.Equal("{A, B, C}", config.Values[0].Value);
        Assert.Equal(["A", "B", "C"], config.ModelValues);
        Assert.Equal(["reserved", "position", "status"], config.Variables);
        Assert.Contains("CONSTANTS\n    A = A\n    B = B\n    C = C\n", config.ConstantsConfig, StringComparison.Ordinal);
        Assert.Equal("a   b\nc", SpecConfig.Uncommented("a (* x *) b\\* y\nc"));
        Assert.Empty(new SpecConfig(new SpecFiles("Nowhere", Fixtures)).Invariants);
    }

    [Fact]
    public void Constants_are_each_named_once_the_last_kept()
    {
        Assert.Equal([new Assigned("B", "{ x, y }"), new Assigned("A", "2")], Assigned.All(" A = 1 B = { x,  y } A = 2"));
    }

    [Fact]
    public void Invariants_say_which_hold_with_what_they_name()
    {
        var invariants = new Invariants(new SpecConfig(new SpecFiles("Reserve", Fixtures)), null, mutant: false);
        var state = new Dictionary<string, Tla> { ["position"] = new Tla.Number("110"), ["reserved"] = new Tla.Number("0") };
        var lines = invariants.Kept(new Dictionary<string, bool> { ["Within"] = false, ["Accounted"] = true }, state);
        Assert.Equal(["  breaks  invariant Within: position <= Limit, with position = 110, Limit = 100", "  keeps   invariant Accounted"], lines);
        Assert.Equal("position <= Limit", Invariants.Definition("Within ==\n  position <= Limit\n\nNext == x", "Within"));
        Assert.Null(Invariants.Definition("Other == 1", "Within"));
        Assert.Equal("a  b", Invariants.Unquoted("a \"x\\\"y\" b"));
    }

    [Fact]
    public void TLC_is_given_the_codes_state_and_its_printed_values_are_read()
    {
        var invariants = new Invariants(new SpecConfig(new SpecFiles("Reserve", Fixtures)), null, mutant: false);
        var module = invariants.Module("ReserveHolds", [new Assigned("position", "80"), new Assigned("last", "<<\"Reserve\", A>>")]);
        Assert.Contains("EXTENDS Reserve, TLC\n\nCONSTANTS A, B, C\n\nHoldsInit ==\n  /\\ position = 80\n", module, StringComparison.Ordinal);
        Assert.Contains("  /\\ PrintT(<<\"Within\", Within>>)\n", module, StringComparison.Ordinal);
        Assert.EndsWith("HoldsNext == UNCHANGED <<position, last>>\n====\n", module, StringComparison.Ordinal);
        Assert.Equal(new Dictionary<string, bool> { ["Within"] = true, ["Accounted"] = false }, invariants.Printed("x\n<<\"Within\", TRUE>>\n<<\"Accounted\", FALSE>>\n"));
        Assert.Equal("Unknown operator: Foo", Assert.Throws<TlcFailure>(() => invariants.Printed("Unknown operator: Foo\n")).Message);
        Assert.Equal("a: b", Tlc.Error("*** Errors: 1\n\na\nb\nc", "none"));
    }

    [Fact]
    public void A_mutants_run_or_a_spec_with_no_invariants_checks_none()
    {
        var mutant = new Invariants(new SpecConfig(new SpecFiles("Reserve", Fixtures)), null, mutant: true);
        Assert.Empty(mutant.Said(State(("position", 80)), ["position"], "<<\"Reserve\">>"));
        var none = new Invariants(new SpecConfig(new SpecFiles("Counter", Fixtures)), null, mutant: false);
        Assert.Empty(none.Said(State(("i", 1)), ["i", "last"], "<<\"Increment\">>"));
    }

    [Fact]
    public void Each_step_taken_counts_its_action_and_the_edge_it_took()
    {
        var counter = Following("Counter", state => state.GetValueOrDefault("i") <= 2);
        var watching = counter.Watching;
        watching.Start(new() { ["i"] = 0 });
        watching.Step(new() { ["i"] = 1 }, [], Drawn("increment"));
        watching.Step(new() { ["i"] = 2 }, [], Drawn("increment"));
        watching.Step(new() { ["i"] = 0 }, [], Drawn("reset"));
        watching.Step(new() { ["i"] = 1 }, [], Drawn("increment"));
        watching.Step(new() { ["i"] = 3 }, [], Drawn("increment"));
        watching.Step(new() { ["i"] = 0 }, [], Drawn("reset"));
        counter.Counted();
        var claim = counter.Claim(0);
        Assert.Contains(" on 1 run (TLC: 10 states, 4 of 19 edges reached) · actions Increment 3 · Reset 1 · left the model 33%", claim, StringComparison.Ordinal);
        Assert.Null(counter.Floor(new Seed(0x5eed), "dotnet test"));
        var never = Following("Counter");
        Assert.EndsWith(
            "(seed 0x5eed), so following it said nothing of that step: widen the steps, or say why it can't with .Unreachable(\"Increment\", \"…\")\n  rerun: dotnet test",
            never.Floor(new Seed(0x5eed), "dotnet test")?.Message,
            StringComparison.Ordinal);
        never.Watching.Start(new() { ["i"] = 0 });
        Assert.Throws<Left>(() => never.Watching.Step(new() { ["i"] = 5 }, [], Drawn("increment")));
    }

    [Fact]
    public void What_was_allowed_is_the_specs_step_for_those_arguments()
    {
        var reserve = Following("Reserve");
        reserve.Watching.Start(new() { ["position"] = 80, ["reserved"] = 0 });
        var left = Assert.Throws<Left>(() => reserve.Watching.Step(new() { ["position"] = 80, ["reserved"] = 30 }, [Drawn("reserve", "A").Later], Drawn("reserve", "A")));
        Assert.EndsWith(
            "step 1 is not one spec Reserve allows: reserve(\"A\")\n  allowed position = 80, reserved = 15\n  did     position = 80, reserved = 30\n  differs reserved 15 → 30",
            left.Message,
            StringComparison.Ordinal);
        Assert.Equal("spec Reserve", left.Key);
        Assert.Equal("\n  invariants Within, Accounted not checked: the steps don't name status, which TLC needs", left.More());
    }

    [Fact]
    public void Without_TLC_the_invariants_say_how_to_check_them()
    {
        var invariants = new Invariants(new SpecConfig(new SpecFiles("Reserve", Fixtures)), null, mutant: false);
        var all = State(("position", 80), ("reserved", 30));
        all["status"] = new Tla.Map([("A", new Tla.Text("approved"))]);
        Assert.Equal(["  invariants Within, Accounted not checked: set PROPTASTIC_TLC to TLC's tla2tools.jar"], invariants.Said(all, ["last", "position", "reserved", "status"], "<<\"Reserve\", A>>"));
    }

    [Fact]
    public void A_steps_arguments_are_compared_each_with_its_own_kind()
    {
        var step = new SpecStep("reserve", ["A", 1]);
        Assert.Equal("Reserve", step.Action);
        Assert.Equal("<<\"Reserve\", A, 1>>", step.Tla(["A"]));
        Assert.True(step.IsLast(new Tla.Seq([new Tla.Text("Reserve"), new Tla.Text("A"), new Tla.Number("1")])));
        Assert.False(step.IsLast(new Tla.Seq([new Tla.Text("Reserve"), new Tla.Text("A"), new Tla.Text("1")])));
        Assert.False(step.IsLast(new Tla.Seq([new Tla.Text("Reserve"), new Tla.Text("A")])));
        Assert.Equal("", new SpecStep("", []).Action);
    }

    [Fact]
    public void Only_over_half_the_steps_leaving_is_warned_of()
    {
        Assert.Empty(SpecActions.Warned(50));
        Assert.StartsWith("\n! most steps left the model", SpecActions.Warned(51), StringComparison.Ordinal);
        Assert.Equal(33, SpecActions.Share(1, 3));
        Assert.Equal(0, SpecActions.Share(0, 0));
    }
}
