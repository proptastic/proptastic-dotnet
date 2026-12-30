using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Proptastic.Choices;
using Proptastic.Report;
using Proptastic.Running;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Running;

/// <summary>A replay token (decision 226): when a failure prints one, and the one input it runs.</summary>
public class ReplayTokenTests
{
    private const string Test = "A_replayed_property";

    private static readonly string Only = $"--only='{typeof(ReplayTokenTests).FullName}#{Test}'";

    private static readonly Domain<Order> Orders =
        Domain(Integers().AtLeast(0), Booleans(), (held, open) => new Order(held, open));

    /// <summary>An order with no source form, so nothing can pin one.</summary>
    private sealed class Order(int held, bool open)
    {
        internal int Held => held;

        internal bool Open => open;

        public override string ToString() => held + (open ? " open" : " shut");
    }

    private static string Kept => Settings.Said("PROPTASTIC_DIR")!;

    /// <summary>What follows under the test's own settings, the rerun line the CLI's whatever runs these tests, and <paramref name="said"/>.</summary>
    private static IDisposable With(params (string Variable, string Value)[] said) =>
        Settings.Within(said.Prepend(("PROPTASTIC_COMMANDS", "proptastic")).ToDictionary(setting => setting.Item1, setting => setting.Item2));

    private static IDisposable Replaying(string token, params (string Variable, string Value)[] said) => With([.. said, ("PROPTASTIC_REPLAY", token)]);

    private static JsonNode Event() =>
        JsonNode.Parse(File.ReadAllText(Assert.Single(Directory.GetFiles(Path.Combine(Kept, "events")))))!;

    private static string Token() => (string)Event()["token"]!;

    private static string SavedFile() => Assert.Single(Directory.GetFiles(Path.Combine(Kept, "counterexamples")));

    private static string[] Report(Action property) => Assert.Throws<PropertyFailedException>(property).Report().Split('\n');

    private static string Refusal(Action property) => Assert.Throws<ArgumentException>(property).Message;

    private static string Printed(Action property)
    {
        using var @out = new StringWriter { NewLine = "\n" };
        using (Proptastic.Running.Printed.To(@out, TextWriter.Null))
        {
            property();
        }
        return @out.ToString();
    }

    private static void Small(Order order) => Assert.True(order.Held < 1000 || order.Open);

    private static void Numbers(int most = 1000) => ForAll(Integers()).Check(number => Assert.True(number < most), Test);

    private static void OrdersOf(Action<Order> check) =>
        ForAll(Orders).Allow("nondeterministic", "counts its checks").Example(new Order(0, true)).Check(check, Test);

    private static string Misfit(string token) =>
        $"proptastic: the replay token {token[..12]}_… doesn't fit {Test}: it's from another test, or this one's domains have changed since";

    [Fact]
    public void An_input_with_no_source_form_has_a_replay_line_before_its_rerun()
    {
        using var said = With();
        var report = Report(() => OrdersOf(Small));
        var token = "pt1_" + ((string)Event()["id"]!)[1..] + "_1000_0";
        Assert.Equal(token, Token());
        Assert.Equal($"                 replay: proptastic run {Only} --replay={token}", report[3]);
        Assert.StartsWith($"                  rerun: proptastic run {Only} --seed=", report[4], StringComparison.Ordinal);
        Assert.Equal(5, report.Length);
    }

    [Fact]
    public void An_input_a_pin_holds_has_its_token_in_the_event_alone()
    {
        using var said = With();
        Assert.DoesNotContain(Report(() => Numbers()), line => line.Contains("replay:", StringComparison.Ordinal));
        Assert.Matches("^pt1_[0-9a-f]{8}_1999$", Token());
    }

    [Fact]
    public void A_saved_counterexamples_failure_has_a_replay_line_though_a_pin_holds_it()
    {
        using var said = With();
        Report(() => Numbers());
        var report = Report(() => Numbers());
        Assert.Contains("failed on its saved counterexample", report[0], StringComparison.Ordinal);
        Assert.Equal($"                 replay: proptastic run {Only} --replay={Token()}", report[3]);
    }

    [Fact]
    public void A_corpus_entrys_failure_has_a_replay_line()
    {
        using var said = With(("PROPTASTIC_CORPUS_RECORD", "true"));
        Report(() => Numbers());
        File.Delete(SavedFile());
        var report = Report(() => Numbers());
        Assert.Contains(" failed after 1 try ", report[0], StringComparison.Ordinal);
        Assert.StartsWith("                 replay: ", report[3], StringComparison.Ordinal);
    }

    [Fact]
    public void Every_failure_has_a_replay_line_when_asked_but_a_pinned_examples()
    {
        using var said = With(("PROPTASTIC_TOKENS", "ON"));
        var report = Report(() => Numbers());
        Assert.Equal(["pin it", "replay", "rerun"], report[2..].Select(line => line.Trim().Split(':')[0]));
        Assert.EndsWith(" --replay=" + Token(), report[3], StringComparison.Ordinal);
        Report(() => ForAll(Integers()).Example(1).Check(_ => Assert.Fail(), Test));
        Assert.False(Event().AsObject().ContainsKey("token"));
    }

    /// <summary>Saved choices give a token its length: 12 characters, then 2 for each digit, 3 for a ten.</summary>
    [Theory]
    [InlineData("1", null, true)]
    [InlineData("10", null, false)]
    [InlineData("10", "on", true)]
    public void A_token_of_a_thousand_characters_is_the_longest_shown_unless_asked(string first, string? tokens, bool shown)
    {
        using var said = With(("PROPTASTIC_SHRINK", "false"), ("PROPTASTIC_TOKENS", tokens ?? ""));
        var digits = Lists(Integers().AtLeast(0).AtMost(99)).OfSize(494);
        void Property() => ForAll(digits).Check(numbers => Assert.Empty(numbers), Test);
        Report(Property);
        var file = SavedFile();
        File.WriteAllText(file, $"seed=1\nchoices={first}/99{string.Concat(Enumerable.Repeat(" 1/99", 493))}\n");
        var report = string.Join('\n', Report(Property));
        Assert.Equal(999 + first.Length, Token().Length);
        Assert.Equal(shown, report.Contains(" --replay=" + Token(), StringComparison.Ordinal));
    }

    [Fact]
    public void A_token_runs_its_input_alone_and_fails_unshrunk()
    {
        using var kept = With();
        Report(() => OrdersOf(Small));
        var (token, seen) = (Token(), new List<string>());
        using var said = Replaying(token, ("PROPTASTIC_SEED", "0x5eed"), ("PROPTASTIC_CORPUS_RECORD", "true"));
        var report = Report(() => OrdersOf(order =>
        {
            seen.Add(order.ToString());
            Small(order);
        }));
        Assert.Equal(["1000 shut"], seen);
        Assert.Equal(
            [
                $"{Test} failed on the replayed input",
                "  counterexample: order = 1000 shut",
                $"          replay: proptastic run {Only} --replay={token}",
            ],
            report);
        var told = Event();
        Assert.Equal(("property-failed", token, false), ((string)told["reason"]!, (string)told["token"]!, (bool)told["shrunk"]!));
        Assert.Equal((null, 0, "0x5eed"), ((string?)told["rerun"], (int)told["tries"]!, (string)told["seed"]!));
        Assert.Contains("choices=1000/2147483647 0/1\n", File.ReadAllText(SavedFile()), StringComparison.Ordinal);
        Assert.False(Directory.Exists(Settings.Said("PROPTASTIC_CORPUS")!) && Directory.EnumerateFiles(Settings.Said("PROPTASTIC_CORPUS")!, "c*", SearchOption.AllDirectories).Any());
    }

    [Fact]
    public void A_token_a_pin_holds_still_shows_the_pin()
    {
        using var kept = With();
        Report(() => Numbers());
        using var said = Replaying(Token());
        var report = Report(() => Numbers());
        Assert.Equal(["  counterexample: number = 1000", "          pin it: .Example(1000)"], report[1..3]);
        Assert.StartsWith("          replay: ", report[3], StringComparison.Ordinal);
        Assert.Equal(4, report.Length);
    }

    [Fact]
    public void A_token_whose_input_passes_says_so_and_changes_no_saved_file()
    {
        using var kept = With();
        Report(() => OrdersOf(Small));
        var (token, saved) = (Token(), File.ReadAllText(SavedFile()));
        using var said = Replaying(token, ("PROPTASTIC_SEED", "0x5eed"));
        Assert.Equal($"{Test} passed on the replayed input\n", Printed(() => OrdersOf(_ => { })));
        Assert.Equal(saved, File.ReadAllText(SavedFile()));
        var told = Event().AsObject();
        Assert.Equal(("property-passed", token), ((string)told["reason"]!, (string)told["token"]!));
        Assert.Equal((1, 0, 0), ((int)told["tries"]!, (int)told["discarded"]!, (int)told["corpus"]!));
        Assert.Equal(("0x5eed", "local"), ((string)told["seed"]!, (string)told["profile"]!));
        Assert.Empty(told["statistics"]!.AsObject());
        Assert.InRange((long)told["durationMs"]!, 0, 60_000);
        Assert.False(told.ContainsKey("howSure"));
        var manifest = JsonNode.Parse(File.ReadAllText(Path.Combine(Kept, "properties.json")))!;
        Assert.Equal(("0x5eed", "setting"), ((string)manifest["properties"]![0]!["seed"]!, (string)manifest["properties"]![0]!["seeded"]!));
    }

    [Fact]
    public void An_input_the_check_now_assumes_away_is_discarded_not_passed()
    {
        using var kept = With();
        Report(() => OrdersOf(Small));
        using var said = Replaying(Token());
        Assert.Equal($"{Test} discarded the replayed input: Assume\n", Printed(() => OrdersOf(order => Assume(order.Held < 1000))));
        Assert.Equal((0, 1), ((int)Event()["tries"]!, (int)Event()["discarded"]!));
    }

    [Fact]
    public void What_an_agent_reads_first_says_it_was_replayed()
    {
        using var kept = With();
        Report(() => Numbers());
        using var said = Replaying(Token(), ("PROPTASTIC_AGENT", "on"));
        var message = Assert.Throws<PropertyFailedException>(() => Numbers()).Message;
        Assert.StartsWith("proptastic: FAIL · a property failed on the replayed input\n", message, StringComparison.Ordinal);
    }

    [Fact]
    public void Colour_paints_what_a_replay_prints()
    {
        var painted = Colour.Paint($"{Test} failed on the replayed input\n  counterexample: order = 1000 shut\n          replay: proptastic run");
        Assert.StartsWith($"\u001b[1m{Test}\u001b[0m \u001b[1;31mfailed\u001b[0m on the replayed input\n", painted, StringComparison.Ordinal);
        Assert.EndsWith("\n          \u001b[2mreplay:\u001b[0m \u001b[36mproptastic run\u001b[0m", painted, StringComparison.Ordinal);
    }

    /// <summary>Each domain here draws otherwise than the token says: refused before the check runs.</summary>
    [Fact]
    public void A_token_for_other_domains_is_refused_before_its_check_runs()
    {
        using var kept = With();
        Report(() => OrdersOf(Small));
        var (token, ran) = (Token(), 0);
        using var said = Replaying(token);
        void Refused<T>(Domain<T> other) => Assert.Equal(Misfit(token), Refusal(() => ForAll(other).Check(_ => ran++, Test)));
        Refused(Integers().AtLeast(0));
        Refused(Domain(Integers().AtLeast(0), Booleans(), Booleans(), (held, _, _) => held));
        Refused(Domain(Integers().AtLeast(0).AtMost(999), Booleans(), (held, _) => held));
        // the values fit, but not under their bounds
        Refused(Domain(Integers().AtLeast(0).AtMost(5000), Booleans(), (held, _) => held));
        Assert.Equal(0, ran);
    }

    [Fact]
    public void A_filter_that_rejects_other_domains_values_refuses_them()
    {
        using var said = Replaying("pt1_50f2b393_7");
        Assert.Equal(Misfit("pt1_50f2b393_7"), Refusal(() => ForAll(Integers().Filter(_ => false)).Check(_ => { }, Test)));
    }

    [Fact]
    public void Another_tests_token_is_refused_though_its_domains_are_the_same()
    {
        var bounds = ChoiceSequence.Parse("1000/2147483647 0/1").Choices;
        var other = Proptastic.Files.Token.Of("Another#Test", bounds, null)!.ToString();
        using (Replaying(other))
        {
            Assert.Equal(Misfit(other), Refusal(() => OrdersOf(Small)));
        }
        using (Replaying(Proptastic.Files.Token.Of($"{typeof(ReplayTokenTests).FullName}#{Test}", bounds, null)!.ToString()))
        {
            Assert.Equal($"{Test} failed on the replayed input", Report(() => OrdersOf(Small))[0]);
        }
    }

    [Theory]
    [InlineData("pt1_50f2b39")]
    [InlineData("pt2_50f2b393_1")]
    public void A_token_not_whole_or_of_a_later_form_is_refused(string said)
    {
        using var replay = Replaying(said);
        Assert.Equal(
            $"proptastic: PROPTASTIC_REPLAY is {said}, which isn't a whole replay token: copy all of it from the failure's replay line, pt1_ and what follows",
            Refusal(() => OrdersOf(Small)));
    }

    private static void Withdrawing(int fee, bool @fixed) =>
        ForAll(Steps(() => new Account())
            .Step(
                "withdraw",
                FromState((Account account) => Integers().AtLeast(0).AtMost(Math.Max(0, account.Balance))),
                (account, amount) => account.Balance -= amount + (account.Balance > amount ? 0 : fee))
            .Invariant("not below zero", account => @fixed || account.Balance >= 0)).Check(Test);

    /// <summary>Steps drawn before they run, each amount up to <paramref name="most"/>.</summary>
    private static void Depositing(int most, Action ran) =>
        ForAll(Steps(() => new Account())
            .Step("deposit", Integers().AtLeast(1).AtMost(most), (account, amount) =>
            {
                ran();
                account.Balance += amount;
            })
            .Invariant("under twenty", account => account.Balance < 20)).Check(Test);

    private sealed class Account
    {
        internal int Balance { get; set; } = 10;
    }

    [Fact]
    public void A_stateful_runs_token_replays_its_steps_and_may_go_on_past_them()
    {
        using var kept = With();
        Report(() => Withdrawing(1, false));
        var token = Token();
        using var said = Replaying(token);
        var report = Report(() => Withdrawing(1, false));
        Assert.Equal($"{Test} failed on the replayed input", report[0]);
        Assert.StartsWith("steps:", report[1].TrimStart(), StringComparison.Ordinal);
        Assert.Equal($"{Test} passed on the replayed input\n", Printed(() => Withdrawing(1, true)));
        var other = string.Concat("pt1_00000000", token.AsSpan(12));
        using (Replaying(other))
        {
            Assert.Equal(Misfit(other), Refusal(() => Withdrawing(1, true)));
        }
    }

    [Fact]
    public void Steps_drawn_under_other_bounds_are_refused_before_they_run()
    {
        using var kept = With();
        Report(() => Depositing(20, () => { }));
        var (token, ran) = (Token(), 0);
        using var said = Replaying(token);
        Assert.Equal(Misfit(token), Refusal(() => Depositing(21, () => ran++)));
        Assert.Equal(0, ran);
    }

    [Fact]
    public void A_run_on_threads_token_replays_its_schedule_and_claims_nothing()
    {
        using var kept = With();
        void Property(bool @fixed) => ForAll(Steps(() => new Account())
            .Step(
                "withdraw",
                FromState((Account account) => Integers().AtLeast(1).AtMost(20)),
                (account, amount) => account.Balance -= @fixed ? 0 : amount)
            .Invariant("not below zero", account => account.Balance >= 0)).Threads(2).Check(Test);
        Report(() => Property(false));
        using var said = Replaying(Token());
        Assert.Equal($"{Test} failed on the replayed input", Report(() => Property(false))[0]);
        Assert.Equal($"{Test} passed on the replayed input\n", Printed(() => Property(true)));
    }

    [Fact]
    public void A_replay_judged_once_it_ran_runs_again_to_be_judged()
    {
        using var kept = With();
        var following = new Later();
        var asked = new Asked(
            Test, source => [source.Choice(9)], _ => following.Ran(), ["digit"], [], null, null, typeof(ReplayTokenTests).Assembly,
            new Identity(typeof(ReplayTokenTests), Test))
        {
            Following = following,
        };
        var token = Proptastic.Files.Token.Of(asked.Identity!.Id, [new Choice(3, 9)], null)!.ToString();
        using var said = Replaying(token);
        Assert.Equal($"{Test} failed on the replayed input", Report(() => new Run(asked).Check())[0]);
        Assert.Equal(2, following.Runs);
        following.Fails = false;
        Assert.Equal($"{Test} passed on the replayed input\n", Printed(() => new Run(asked).Check()));
        Assert.Equal(3, following.Runs);
    }

    /// <summary>What a run follows that finds a step failed once the runs ran, and fails each it judges as it runs.</summary>
    private sealed class Later : IFollowed
    {
        internal int Runs { get; private set; }

        internal bool Fails { get; set; } = true;

        public Unit Unit => Unit.Tries;

        public bool JudgesLater => true;

        internal void Ran() => Assert.False(++Runs == 2, "judged");

        public void Counted() => Assert.Fail("a replay counts no try");

        public Unmet? Floor(Seed seed, string? rerun) => throw new InvalidOperationException("a replay is held to no floor");

        public string Claim(int random) => throw new InvalidOperationException("a replay claims nothing");

        public void Said(Proptastic.Json.JsonObject @event) => Assert.Fail("a replay's event says nothing of what's followed");

        public bool FailedLater() => Fails;
    }
}
