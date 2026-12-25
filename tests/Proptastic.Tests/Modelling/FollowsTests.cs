using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Proptastic.Modelling;
using Proptastic.Running;
using Proptastic.Tests.Isolation;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Modelling;

/// <summary><c>Follows</c>: each try's answer must be the model's, and a pass says what it followed, how often each outcome came up, and how sure it is (decisions 33, 37 and 77).</summary>
public class FollowsTests
{
    private static string Kept => Settings.Said("PROPTASTIC_DIR")!;

    /// <summary>Years, as digits: 0 to 9.</summary>
    private static Property<int> Years => ForAll(Integers().AtLeast(0).AtMost(9));

    /// <summary>What following <c>LeapYear</c> on <paramref name="property"/> printed, the code answering as <paramref name="answer"/> says; it throws where the property fails.</summary>
    private static string Followed<TAnswer>(Property<int> property, Func<int, TAnswer> answer, string test, Func<ModelSession>? start = null)
    {
        using var @out = new StringWriter();
        using (Printed.To(@out, TextWriter.Null))
        {
            property.Follows(_ => (start ?? ScriptedModel.LeapYear)(), answer, (test, "", 0));
        }
        return @out.ToString().ReplaceLineEndings("\n");
    }

    private static string Failure<TAnswer>(Property<int> property, Func<int, TAnswer> answer, string test, Func<ModelSession>? start = null) =>
        Assert.Throws<PropertyFailedException>(() => Followed(property, answer, test, start)).Message.ReplaceLineEndings("\n");

    [Fact]
    public void A_pass_says_what_it_followed_how_often_each_outcome_came_up_and_how_sure()
    {
        var told = Followed(Years.Seed(0x5eed).Tries(20), year => year % 4 == 0, "Leaps").Split('\n');
        Assert.StartsWith("followed model LeapYear 1.2.0 on 20 tries (command; proved leap_iff) · outcomes leap ", told[0], StringComparison.Ordinal);
        Assert.Contains(" · common ", told[0], StringComparison.Ordinal);
        Assert.Equal("  how sure: 0 of 20 tries failed, so under 14% of inputs drawn this way fail it (95% confidence)", told[1]);
    }

    [Fact]
    public void An_answer_the_model_doesnt_give_fails_shrunk()
    {
        var failure = Failure(Years.Seed(0x5eed), year => year % 2 == 0, "Evens");
        Assert.StartsWith("does not follow model LeapYear 1.2.0 (command)\nmodel LeapYear said false, code said true (outcome common)\n\nEvens failed after ", failure, StringComparison.Ordinal);
        Assert.Contains("  shrunk counterexample: year = 2\n", failure, StringComparison.Ordinal);
    }

    [Fact]
    public void An_outcome_that_never_came_up_fails_a_pass_saying_how_to_see_it_again()
    {
        var failure = Failure(Years.Seed(0x5eed).Example(4).Tries(0), year => year % 4 == 0, "OnlyLeaps");
        Assert.StartsWith(
            "model LeapYear's outcome common never came up in 1 try (seed 0x5eed), so following it said nothing of that case: "
            + "widen the domains, or say why it can't with .Unreachable(\"common\", \"…\")",
            failure,
            StringComparison.Ordinal);
    }

    [Fact]
    public void An_unreachable_outcome_is_said_why_and_fails_when_it_comes_up()
    {
        var told = Followed(Years.Example(4).Tries(0).Unreachable("common", "every year is a leap"), year => year % 4 == 0, "Unreachable");
        Assert.Equal("followed model LeapYear 1.2.0 on 1 try (command; proved leap_iff) · outcomes leap 1 · common unreachable (every year is a leap)\n", told);
        var failure = Failure(Years.Seed(0x5eed).Tries(20).Unreachable("common", "every year is a leap"), year => year % 4 == 0, "CameUp");
        Assert.StartsWith("model LeapYear's outcome common came up ", failure, StringComparison.Ordinal);
        Assert.Contains(" (seed 0x5eed), but .Unreachable said: every year is a leap", failure, StringComparison.Ordinal);
    }

    [Fact]
    public void An_answer_the_model_doesnt_give_shrinks_to_the_shortest_input_that_fails()
    {
        ModelSession Counting() => new("command", new ScriptedModel(ScriptedModel.CountHello, ScriptedModel.CountAnswer));
        // The counter's code wraps after 3, so it fails from the fourth increment on.
        foreach (var seed in new ulong[] { 0x5eed, 0x1 })
        {
            using var own = OwnFoldersAttribute.Fresh();
            var failure = Assert.Throws<PropertyFailedException>(() =>
                ForAll(Lists(Integers().AtLeast(0).AtMost(9))).Seed(seed)
                    .Follows(_ => Counting(), increments => increments.Select((_, place) => (place + 1) % 4).ToList(), ("Wraps", "", 0))).Message;
            Assert.StartsWith("does not follow model Counter 0.1.0 (command)\nmodel Counter said [1, 2, 3, 4], code said [1, 2, 3, 0] (outcome counted)\n", failure, StringComparison.Ordinal);
            Assert.Contains("\n  shrunk counterexample: increments = [_, _, _, _]\n", failure, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void An_unreachable_outcome_the_model_hasnt_got_is_refused()
    {
        var failure = Failure(Years.Unreachable("ordinary", "never"), _ => true, "Ordinary");
        Assert.Equal("proptastic: the model LeapYear has no outcome \"ordinary\": it has leap, common", failure);
    }

    [Fact]
    public void A_model_that_cant_start_fails_the_property_with_why()
    {
        var failure = Failure(Years, _ => true, "Unstarted", () => throw new ModelFailure("proptastic: couldn't start the model"));
        Assert.Equal("proptastic: couldn't start the model", failure);
    }

    [Fact]
    public void A_lean_model_that_cant_start_skips_saying_how_to_build_it_and_fails_under_ci()
    {
        var unstarted = new ModelFailure("no such program", new UnstartedLean("Counter", "/m/.lake/build/bin/counter", "/m"));
        var skipped = new List<string>();
        // outside CI, which the runners set: a blank setting is no setting
        using (Settings.Within(new Dictionary<string, string> { ["PROPTASTIC_DIR"] = Kept, ["CI"] = "" }))
        {
            Years.Follows(_ => throw unstarted, _ => true, ("Skipped", "", 0), skipped.Add);
        }
        Assert.Equal(
            "proptastic: Skipped skipped: couldn't start the Lean model Counter, /m/.lake/build/bin/counter: run `lake build` in /m, "
            + "or set PROPTASTIC_MODEL_UNAVAILABLE_SKIP=off to fail instead",
            Assert.Single(skipped));
        foreach (var (variable, value) in new[] { ("CI", "true"), ("PROPTASTIC_MODEL_UNAVAILABLE_SKIP", "off") })
        {
            using (Settings.Within(new Dictionary<string, string> { ["PROPTASTIC_DIR"] = Kept, [variable] = value }))
            {
                Assert.Equal("no such program", Failure(Years, _ => true, "Failed", () => throw unstarted));
            }
        }
    }

    [Fact]
    public void Under_xunit_a_skip_is_its_assert_skip()
    {
        var skip = ModelSkip.Found();
        Assert.Equal("Xunit.Assert.Skip", $"{skip?.DeclaringType?.FullName}.{skip?.Name}");
    }

    [Fact]
    public void A_models_error_fails_the_try()
    {
        ModelSession Broken() => new("command", new ScriptedModel(ScriptedModel.LeapHello, _ => """{"error":"no years"}"""));
        var failure = Failure(Years.Seed(0x5eed), _ => true, "Broken", Broken);
        Assert.StartsWith("the model LeapYear said: no years\n\n", failure, StringComparison.Ordinal);
    }

    [Fact]
    public void A_pass_writes_the_model_and_its_outcomes_in_its_event()
    {
        Followed(Years.Seed(0x5eed).Tries(20), year => year % 4 == 0, "Evented");
        var @event = JsonNode.Parse(File.ReadAllText(Assert.Single(Directory.GetFiles(Path.Combine(Kept, "events")))))!;
        Assert.Equal("property-passed", (string?)@event["reason"]);
        Assert.Equal("""{"name":"LeapYear","version":"1.2.0","kind":"command","proved":["leap_iff"]}""", @event["model"]!.ToJsonString());
        var outcomes = @event["outcomes"]!.AsArray();
        Assert.Equal(["leap", "common"], outcomes.Select(outcome => (string?)outcome!["name"]));
        Assert.All(outcomes, outcome => Assert.StartsWith("year = ", (string?)outcome!["smallest"], StringComparison.Ordinal));
        Assert.Equal(20, outcomes.Sum(outcome => (int)outcome!["count"]!));
    }

    [Fact]
    public void An_answer_the_model_doesnt_give_is_keyed_on_the_model_its_other_refusals_are_not()
    {
        var following = new Following(ScriptedModel.LeapYear(), []);
        var unwritten = new Dictionary<double, int> { [1.5] = 1 };
        string Key(Action body)
        {
            try
            {
                body();
                return "none";
            }
            catch (Unfollowed unfollowed)
            {
                return unfollowed.Key ?? "unkeyed";
            }
        }
        Assert.Equal("follows model LeapYear 1.2.0", Key(() => following.Tried([4L], "4", () => false)));
        Assert.Equal("unkeyed", Key(() => following.Tried([4L], "4", () => unwritten)));
        Assert.Equal("unkeyed", Key(() => following.Tried([unwritten], "", () => true)));
        Assert.Equal("none", Key(() => following.Tried([4L], "4", () => true)));
    }

    [Fact]
    public void A_model_that_stops_or_says_no_object_is_refused_by_what_it_did()
    {
        Assert.Equal("proptastic: the model stopped without a word", Assert.Throws<ModelFailure>(() => new ModelSession("command", new ScriptedModel(null))).Message);
        Assert.Equal(
            "proptastic: the model's first line, naming the model and its outcomes, isn't a JSON object: hello",
            Assert.Throws<ModelFailure>(() => new ModelSession("command", new ScriptedModel("hello"))).Message);
        var stopped = new ModelSession("command", new ScriptedModel(ScriptedModel.LeapHello) { Refusing = true });
        Assert.Equal("the model LeapYear stopped (Broken pipe)", Assert.Throws<ModelFailure>(() => stopped.Ask(new ModelJson.Arr([]))).Message);
        var silent = new ModelSession("command", new ScriptedModel(ScriptedModel.LeapHello));
        Assert.Equal("the model LeapYear stopped without a word", Assert.Throws<ModelFailure>(() => silent.Ask(new ModelJson.Arr([]))).Message);
    }
}
