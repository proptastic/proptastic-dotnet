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
