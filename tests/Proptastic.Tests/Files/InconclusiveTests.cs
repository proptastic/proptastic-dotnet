using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Proptastic.Report;
using Proptastic.Running;
using Proptastic.Tests.Contract;
using Xunit;
using static Proptastic.Properties;
using static Proptastic.Tests.Contract.Contract;

namespace Proptastic.Tests.Files;

/// <summary>
/// A property that fails though no input broke its check leaves a <c>property-inconclusive</c>
/// event, held to the contract's schema, saying why (decision 218), and saves nothing to replay.
/// </summary>
public class InconclusiveTests
{
    private static string Kept => Settings.Said("PROPTASTIC_DIR")!;

    /// <summary>The event's fields, in the order Java's has them.</summary>
    private static readonly string[] Fields =
        ["schema", "edition", "reason", "property", "run", "started", "why", "names", "tries", "discarded", "seed", "rerun", "durationMs", "rendered"];

    /// <summary>
    /// The property's event, once it failed with <paramref name="failure"/>: a
    /// <c>property-inconclusive</c> one, for <paramref name="why"/>, that the schema allows, its
    /// fields in Java's order and its <c>rendered</c> the failure's message; no counterexample saved.
    /// </summary>
    internal static JsonNode Told(string why, Exception failure)
    {
        var told = JsonNode.Parse(File.ReadAllText(Assert.Single(Directory.GetFiles(Path.Combine(Kept, "events")))))!;
        var schema = new Schema(JsonNode.Parse(File.ReadAllText(PathOf("contract/schemas/events/v1.json")))!);
        Assert.Empty(schema.Problems(told));
        Assert.Equal(("property-inconclusive", "csharp", why), ((string)told["reason"]!, (string)told["edition"]!, (string)told["why"]!));
        Assert.Equal(Fields, told.AsObject().Select(field => field.Key));
        Assert.Equal(failure.Message, (string)told["rendered"]!);
        var saved = Path.Combine(Kept, "counterexamples");
        Assert.False(Directory.Exists(saved) && Directory.EnumerateFiles(saved).Any());
        return told;
    }

    private static string[] Names(JsonNode told) => [.. told["names"]!.AsArray().Select(name => (string)name!)];

    [Fact]
    public void A_failed_health_check_names_the_checks_it_failed()
    {
        var failure = Assert.Throws<InvalidOperationException>(
            () => ForAll(Integers()).Seed(0x5eed).Check(number => Assume(number % 100 == 0), "Hundreds"));
        var told = Told("healthCheck", failure);
        Assert.Equal(["filter"], Names(told));
        Assert.Equal(("InconclusiveTests#Hundreds", "0x5eed"), ((string)told["property"]!, (string)told["seed"]!));
        Assert.True((int)told["discarded"]! > (int)told["tries"]!);
    }

    [Fact]
    public void A_model_with_no_end_fails_its_check_with_an_inconclusive_event()
    {
        var slow = Steps(() => new int[1]).Step("add", count => count[0]++);
        var failure = Assert.Throws<PropertyFailedException>(() => ForAll(slow).Seed(0x5eed).InEveryState(count => count[0]).Check("Slow"));
        Assert.StartsWith("Slow failed: the 50 steps a run may take didn't reach every state", failure.Message, StringComparison.Ordinal);
        var told = Told("states", failure);
        Assert.Empty(Names(told));
        Assert.Null(told["howSure"]);
    }

    [Fact]
    public void A_run_that_gave_up_names_what_discarded_its_tries_and_has_its_rerun_line()
    {
        var failure = Assert.Throws<PropertyFailedException>(
            () => ForAll(Integers()).Tries(1).Check(number => Assume(false), "Sevens"));
        var told = Told("gaveUp", failure);
        Assert.Equal([Rejection.Assumed], Names(told));
        Assert.Equal((0, 11), ((int)told["tries"]!, (int)told["discarded"]!));
        // the message has no rerun line, but the event has one, as the seed was drawn afresh
        Assert.DoesNotContain("rerun", failure.Message, StringComparison.Ordinal);
        Assert.Contains("PROPTASTIC_SEED=" + (string)told["seed"]!, (string)told["rerun"]!, StringComparison.Ordinal);
    }

    [Fact]
    public void A_run_that_gave_up_names_what_discarded_the_most_not_the_last()
    {
        var calls = 0;
        var failure = Assert.Throws<PropertyFailedException>(
            () => ForAll(Integers()).Tries(1).Check(
                number =>
                {
                    // Assert.Skip discards the first 10 tries, Assume the 11th, the last
                    if (++calls <= 10)
                    {
                        Assert.Skip("not this one");
                    }
                    Assume(false);
                },
                "Mixed"));
        Assert.Equal(["Assert.Skip"], Names(Told("gaveUp", failure)));
        Assert.Contains("Assert.Skip rejected 91% of them (10), so only 0 were checked.", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Of_two_rejecters_that_discarded_as_many_the_first_by_name_is_named()
    {
        var tally = new Discards();
        tally.Add(".Filter(…)");
        tally.Add(".Filter(…)");
        tally.Add("Assume");
        tally.Add("Assume");
        // "Assume" comes before "a filter" in ordinal order, though the filter reached 2 first
        Assert.Equal(("Assume", 2), tally.Most);
    }

    [Fact]
    public void A_filter_that_gave_up_is_named_a_filter()
    {
        var failure = Assert.Throws<PropertyFailedException>(
            () => ForAll(Integers().Filter(number => false)).Tries(1).Check(number => { }, "Filtered"));
        Assert.Equal(["a filter"], Names(Told("gaveUp", failure)));
    }

    [Fact]
    public void A_label_too_rare_is_named()
    {
        var failure = Assert.Throws<PropertyFailedException>(
            () => ForAll(Integers().AtLeast(1).AtMost(1000)).Seed(0x5eed).Check(number => Require(10, number == 500, "five hundred"), "Rare"));
        var told = Told("coverage", failure);
        Assert.Equal(["five hundred"], Names(told));
        Assert.Null((string?)told["rerun"]);
    }

    [Fact]
    public void An_action_that_never_came_up_is_named()
    {
        var increments = Steps(() => new Specs.Count()).Step("increment", count => count.Value++);
        var spec = Spec("Counter", (Specs.Count count) => new Dictionary<string, int> { ["i"] = count.Value }, count => count.Value <= 8, "Fixtures/models/tla/Counter.dot");
        var failure = Assert.Throws<PropertyFailedException>(() => ForAll(increments).Seed(0x5eed).Tries(5).Follows(spec, "Increments"));
        var told = Told("outcomes", failure);
        Assert.Equal(["Reset"], Names(told));
        Assert.Equal(5, (int)told["tries"]!);
    }

    [Fact]
    public void A_step_that_fails_only_once_the_runs_ran_is_flaky_with_no_names()
    {
        var asked = new Asked(
            "Unsteady", _ => [], _ => { }, [], [], new Seed(0x5eed), 5, typeof(InconclusiveTests).Assembly,
            new Identity(typeof(InconclusiveTests), "Unsteady"))
        {
            Following = new Unsteady(),
        };
        var failure = Assert.Throws<PropertyFailedException>(() => new Run(asked).Check());
        var told = Told("flaky", failure);
        Assert.Empty(Names(told));
        Assert.Equal(5, (int)told["tries"]!);
    }

    [Fact]
    public void PROPTASTIC_EVENTS_false_writes_none()
    {
        using (Settings.Within(new Dictionary<string, string> { ["PROPTASTIC_DIR"] = Kept, ["PROPTASTIC_EVENTS"] = "false" }))
        {
            Assert.Throws<PropertyFailedException>(() => ForAll(Integers()).Tries(1).Check(number => Assume(false)));
        }
        Assert.False(Directory.Exists(Path.Combine(Kept, "events")));
    }

    [Fact]
    public void A_refusal_writes_none()
    {
        Assert.Throws<ArgumentException>(
            () => ForAll(Integers()).Seed(0x5eed).Check(number =>
            {
                Require(10, true, "twice");
                Require(20, true, "twice");
            }));
        var events = Path.Combine(Kept, "events");
        Assert.False(Directory.Exists(events) && Directory.EnumerateFiles(events).Any());
    }

    /// <summary>What a run follows that finds a step failed once the runs ran, though none fails when it runs again.</summary>
    private sealed class Unsteady : IFollowed
    {
        public Unit Unit => Unit.Tries;

        public bool JudgesLater => true;

        public void Counted()
        {
        }

        public Unmet? Floor(Seed seed, string? rerun) => null;

        public string Claim(int random) => "";

        public void Said(Proptastic.Json.JsonObject @event)
        {
        }

        public bool FailedLater() => true;
    }
}
