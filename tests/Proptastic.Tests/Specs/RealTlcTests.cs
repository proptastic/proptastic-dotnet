using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using Proptastic.Running;
using Proptastic.Specs;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Specs;

/// <summary>
/// TLC itself saying which of a spec's invariants the code's state keeps. CI gives
/// <c>PROPTASTIC_TEST_TLC</c>, the jar <c>scripts/tlc.sh</c> fetches and pins, so there these always
/// run and fail without it; elsewhere they run where it's given and are reported skipped where it isn't.
/// </summary>
public class RealTlcTests
{
    private const string Skipped = "PROPTASTIC_TEST_TLC names no TLC: sh scripts/tlc.sh <folder>";

    private static readonly string Project = Path.GetFullPath(Path.Combine(Here(), "..", ".."));

    private static readonly string Fixtures = Path.Combine(Project, "Fixtures", "models", "tla");

    private static string? Jar => Environment.GetEnvironmentVariable("PROPTASTIC_TEST_TLC") is { Length: > 0 } jar ? jar : null;

    /// <summary>Whether they run: where TLC is given, and always in CI.</summary>
    private static bool Runs => Jar is not null || Environment.GetEnvironmentVariable("CI") is not null;

    private static string Here([CallerFilePath] string file = "") => file;

    private static Tlc Given() => Tlc.At(Jar ?? throw new InvalidOperationException("CI gives PROPTASTIC_TEST_TLC"));

    [Fact]
    public void TLC_says_which_of_a_specs_invariants_the_codes_state_breaks()
    {
        Assert.SkipUnless(Runs, Skipped);
        var invariants = new Invariants(new SpecConfig(new SpecFiles("Reserve", Fixtures)), Given(), mutant: false);
        var past = new Dictionary<string, Tla>
        {
            ["position"] = new Tla.Number("110"),
            ["reserved"] = new Tla.Number("0"),
            ["status"] = new Tla.Map([("A", new Tla.Text("done")), ("B", new Tla.Text("new")), ("C", new Tla.Text("new"))]),
        };
        Assert.Equal(
            ["  breaks  invariant Within: position <= Limit, with position = 110, Limit = 100", "  keeps   invariant Accounted"],
            invariants.Said(past, ["last", "position", "reserved", "status"], ""));
    }

    [Fact]
    public void A_module_TLC_cant_parse_says_what_TLC_said()
    {
        Assert.SkipUnless(Runs, Skipped);
        var invariants = new Invariants(new SpecConfig(new SpecFiles("Reserve", Fixtures)), Given(), mutant: false);
        var unknown = new Dictionary<string, Tla> { ["position"] = new Tla.Number("80"), ["reserved"] = new Tla.Number("0"), ["status"] = new Tla.Text("Nowhere") };
        var said = Assert.Single(invariants.Said(unknown, ["position", "reserved", "status"], ""));
        Assert.StartsWith("  invariants Within, Accounted not checked: TLC said ", said, StringComparison.Ordinal);
    }

    [Fact]
    public void A_failure_following_a_spec_says_which_invariants_the_state_keeps()
    {
        Assert.SkipUnless(Runs, Skipped);
        var desk = Steps(() => new Desk())
            .Step("reserve", Elements("A", "B", "C"), (state, order) => state.Reserve(order));
        var reserve = Spec("Reserve", (Desk state) => new { state.Position, state.Reserved, state.Status }, _ => true, "Fixtures/models/tla/Reserve.dot");
        string failure;
        using (Settings.Within(new Dictionary<string, string> { ["PROPTASTIC_DIR"] = Settings.Said("PROPTASTIC_DIR")!, ["PROPTASTIC_TLC"] = Jar! }))
        {
            failure = Assert.Throws<PropertyFailedException>(() => ForAll(desk).Seed(1).Follows(reserve)).Message.ReplaceLineEndings("\n");
        }
        Assert.Contains(
            "  differs reserved 15 → 30\n  breaks  invariant Accounted: with Orders = {A, B, C}, status = {A=approved, B=new, C=new}, reserved = 30, Quantity = 15\n"
            + "  keeps   invariant Within\n\n",
            failure,
            StringComparison.Ordinal);
    }

    /// <summary>A desk that reserves twice what an order takes.</summary>
    public sealed class Desk
    {
        public int Position { get; set; } = 80;

        public int Reserved { get; set; }

        public SortedDictionary<string, string> Status { get; } = new(StringComparer.Ordinal) { ["A"] = "new", ["B"] = "new", ["C"] = "new" };

        public void Reserve(string order)
        {
            if (Status[order] != "new")
            {
                return;
            }
            Reserved += 30;
            Status[order] = "approved";
        }
    }
}

/// <summary>TLC itself judging the steps of a spec with no graph (decision 110), where TLC is given and always in CI.</summary>
public class RealTlcTracesTests
{
    private static string? Jar => Environment.GetEnvironmentVariable("PROPTASTIC_TEST_TLC") is { Length: > 0 } jar ? jar : null;

    private static bool Runs => Jar is not null || Environment.GetEnvironmentVariable("CI") is not null;

    private const string Skipped = "PROPTASTIC_TEST_TLC names no TLC: sh scripts/tlc.sh <folder>";

    private static string Followed(StatefulProperty<Count> stateful, string graph)
    {
        using (Settings.Within(new Dictionary<string, string> { ["PROPTASTIC_DIR"] = Settings.Said("PROPTASTIC_DIR")!, ["PROPTASTIC_TLC"] = Jar! }))
        {
            return TracesTests.Followed(stateful, TracesTests.Counted(graph));
        }
    }

    private static string Failure(StatefulProperty<Count> stateful, string graph) =>
        Assert.Throws<PropertyFailedException>(() => Followed(stateful, graph)).Message.ReplaceLineEndings("\n");

    [Fact]
    public void Each_distinct_step_goes_to_TLC_once_the_runs_are_done()
    {
        Assert.SkipUnless(Runs, Skipped);
        var lines = Followed(ForAll(TracesTests.Counter()), TracesTests.Ungraphed()).Split('\n');
        Assert.Matches("^followed spec Counter sha256:[0-9a-f]{8} on 1,000 runs \\(TLC traces: [0-9,]+ steps, [0-9,]+ distinct\\) · actions Increment [0-9,]+ · Reset [0-9,]+ · left the model 0%$", lines[0]);
        Assert.StartsWith("  how sure: 0 of 1,000 runs failed", lines[1], StringComparison.Ordinal);
        Assert.DoesNotContain(lines, line => line.Contains("weren't checked", StringComparison.Ordinal));
    }

    [Fact]
    public void A_step_that_silently_does_nothing_fails_as_the_graph_would_say()
    {
        Assert.SkipUnless(Runs, Skipped);
        var failure = Failure(ForAll(TracesTests.Counter(_ => { })), TracesTests.Ungraphed());
        Assert.Matches("^does not follow spec Counter sha256:[0-9a-f]{8} \\(TLA\\+\\)\n", failure);
        Assert.Contains("step 1 is not one spec Counter allows: increment()\n  allowed i = 1\n  did     i = 0\n  differs i 1 → 0\n  keeps   invariant Small\n", failure, StringComparison.Ordinal);
        Assert.Contains("  shrunk steps: 1. increment()    ← 0\n", failure, StringComparison.Ordinal);
    }

    [Fact]
    public void A_step_far_into_a_run_shrinks_to_the_shortest_run_that_takes_it()
    {
        Assert.SkipUnless(Runs, Skipped);
        var failure = Failure(ForAll(TracesTests.Counter(count => count.Value = count.Value == 3 ? 0 : count.Value + 1)), TracesTests.Ungraphed());
        Assert.Contains("\nstep 4 is not one spec Counter allows: increment()\n  allowed i = 4\n  did     i = 0\n", failure, StringComparison.Ordinal);
        Assert.Contains("  shrunk steps:\n    1. increment()\n    2. increment()\n    3. increment()\n    4. increment()    ← 0\n", failure, StringComparison.Ordinal);
    }

    [Fact]
    public void A_step_the_spec_doesnt_allow_fails_before_an_invariant_the_same_step_breaks()
    {
        Assert.SkipUnless(Runs, Skipped);
        var jumping = TracesTests.Counter(count => count.Value = count.Value == 3 ? 10 : count.Value + 1).Invariant("under ten", count => count.Value < 10);
        Assert.Contains("\nstep 4 is not one spec Counter allows: increment()\n  allowed i = 4\n  did     i = 10\n", Failure(ForAll(jumping), TracesTests.Ungraphed()), StringComparison.Ordinal);
    }

    [Fact]
    public void A_run_must_start_where_the_spec_starts()
    {
        Assert.SkipUnless(Runs, Skipped);
        Assert.StartsWith(
            "the state steps start from, {i=1}, isn't one of spec Counter's initial states\n",
            Failure(ForAll(TracesTests.Counter(start: 1)), TracesTests.Ungraphed()),
            StringComparison.Ordinal);
    }
}
