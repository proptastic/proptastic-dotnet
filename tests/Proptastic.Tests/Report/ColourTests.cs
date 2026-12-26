using System;
using System.Collections.Generic;
using Proptastic.Report;
using Xunit;

namespace Proptastic.Tests.Report;

/// <summary>Where proptastic colours what it prints, and that colour is only ever added (decision 22).</summary>
public class ColourTests
{
    private const string Failure =
        """
        expected: <2> but was: <1>

        Sort_keeps_size failed after 2 tries (seed 0x1ba2e4772f7cf8cc)
          shrunk counterexample: order = new Order(0, 1, 1)  // Order(held, quantity, limit)
                         pin it: [InlineData(0L, 1L, 1L)]
                          rerun: PROPTASTIC_SEED=0x1ba2e4772f7cf8cc dotnet test --filter-method 'T.t'
          ! flaky: it passed when run again
        """;

    private const string Stateful =
        """
        does not follow spec Reserve sha256:a125e337 (TLA+)
        step 2 is not one spec Reserve allows: reserve("B")
          allowed position = 80, reserved = 15, status = {B=rejected}
          did     position = 80, reserved = 30, status = {B=approved}
          differs reserved 15 → 30 · status[B] rejected → approved
          breaks  invariant Within: position <= Limit, with position = 110, Limit = 100
          keeps   invariant Accounted

        A_check_then_execute_desk_doesnt failed after 2 tries (seed 0x5eed)
          shrunk steps:
            1. reserve("A")
            2. reserve("B")    ← position 80, reserved 30
          pin it:
            .Example(Step("reserve", "A"), Step("reserve", "B"))
          rerun:
            PROPTASTIC_SEED=0x5eed dotnet test --filter-method 'T.t'
        """;

    private const string Pass =
        """
        followed model Trading.reserve 0.1.0 on 100 tries (Lean; proved x) · outcomes fits 42
          how sure: 0 of 100 tries failed, so under 3% of inputs drawn this way fail it (95% confidence)
            the bound: if 2.95% of inputs drawn this way failed, all 100 tries would pass
              only 5% of the time
               why: https://example.org/how-sure
        ! most steps left the model: widen the constants TLC checked
        """;

    private const string Invariant =
        """
        invariant "no balance goes below zero" broke after step 3: withdraw("alice", 1)

        t failed after 1 try (seed 0x1)
          shrunk counterexample:
            xs = [0, 0]
            // Order(held, quantity, limit)
        """;

    private const string Threads =
        """
        deadlock: thread 1 holds "NewYork", waits for "London"; thread 2 holds "London", waits for x

        t failed after 5 tries (seed 0x5eed)
          shrunk steps:
            thread 1                          thread 2
            1. move("NewYork", "London", 1)
                 locks "NewYork"
                                              1. move("London", "NewYork", 1)
                                                   waits for "NewYork"
                 unlocks "NewYork"
                 locks and unlocks "NewYork"
                 locks and unlocks
                 → true
          pin it:
            .Example(Thread(BooksStep.Move("NewYork", "London", 1L)), Thread())
        """;

    private const string NoOrder =
        """
        no order of the threads' steps, one at a time, gives what they saw
          they saw:       thread 1: withdraw(2) → true
                          thread 2: withdraw(24) → true
          one at a time:  withdraw(24) → true, then withdraw(2) → false
          the threads left:  balance 74
        invariant "no overdraft" broke after the threads' steps
        step 1 of thread 2 failed: withdraw(60)
        """;

    private static readonly string[] Shaped = [Failure, Stateful, Pass, Invariant, Threads, NoOrder];

    private static Func<string, string?> Env(params string[] pairs)
    {
        var said = new Dictionary<string, string>();
        for (var index = 0; index < pairs.Length; index += 2)
        {
            said[pairs[index]] = pairs[index + 1];
        }
        return variable => said.GetValueOrDefault(variable);
    }

    private static IDisposable With(string variable, string value) =>
        Proptastic.Running.Settings.Within(new Dictionary<string, string> { [variable] = value });

    private static string Painted(string text) => Colour.Paint(text.ReplaceLineEndings("\n"));

    [Fact]
    public void Colour_is_only_ever_added()
    {
        foreach (var text in (string[])[.. Shaped, "a line of no shape"])
        {
            var plain = text.ReplaceLineEndings("\n");
            Assert.Equal(plain, Colour.Stripped(Colour.Paint(plain)));
        }
        foreach (var text in Shaped)
        {
            Assert.NotEqual(text.ReplaceLineEndings("\n"), Painted(text));
        }
        Assert.Equal("expected: <2> but was: <1>", Colour.Paint("expected: <2> but was: <1>"));
    }

    [Fact]
    public void A_failures_roles_are_mutastics()
    {
        var failure = Painted(Failure);
        Assert.Contains("\u001b[1mSort_keeps_size\u001b[0m \u001b[1;31mfailed\u001b[0m after 2 tries", failure, StringComparison.Ordinal);
        Assert.Contains("\u001b[36m0x1ba2e4772f7cf8cc\u001b[0m", failure, StringComparison.Ordinal);
        Assert.Contains("\u001b[2mpin it:\u001b[0m", failure, StringComparison.Ordinal);
        Assert.Contains("\u001b[36m[InlineData(0L, 1L, 1L)]\u001b[0m", failure, StringComparison.Ordinal);
        Assert.Contains("\u001b[1morder = new Order(0, 1, 1)\u001b[0m\u001b[2m  // Order(held, quantity, limit)\u001b[0m", failure, StringComparison.Ordinal);
        Assert.Contains("\n  \u001b[33m! flaky: it passed when run again\u001b[0m", failure, StringComparison.Ordinal);
    }

    [Fact]
    public void A_passs_roles_are_mutastics()
    {
        var pass = Painted(Pass);
        Assert.StartsWith("\u001b[32mfollowed\u001b[0m model \u001b[1mTrading.reserve", pass, StringComparison.Ordinal);
        Assert.Contains("\u001b[36m0.1.0\u001b[0m", pass, StringComparison.Ordinal);
        Assert.Contains("\u001b[33m! most steps", pass, StringComparison.Ordinal);
        Assert.Contains("    \u001b[2mthe bound:\u001b[0m if 2.95%", pass, StringComparison.Ordinal);
        Assert.Contains("\n      only 5% of the time\n", pass, StringComparison.Ordinal);
        Assert.Contains("\u001b[2mwhy:\u001b[0m \u001b[36mhttps://example.org/how-sure\u001b[0m", pass, StringComparison.Ordinal);
    }

    [Fact]
    public void A_stateful_failures_roles_are_mutastics()
    {
        var stateful = Painted(Stateful);
        Assert.StartsWith("\u001b[1;31mdoes not follow\u001b[0m spec", stateful, StringComparison.Ordinal);
        Assert.Contains("\u001b[2m2.\u001b[0m \u001b[1mreserve(\"B\")\u001b[0m", stateful, StringComparison.Ordinal);
        Assert.Contains(
            "  \u001b[2mdiffers\u001b[0m \u001b[33mreserved\u001b[0m 15 → 30 · \u001b[33mstatus[B]\u001b[0m rejected → approved\n",
            stateful,
            StringComparison.Ordinal);
        Assert.Contains("  \u001b[1;31mbreaks\u001b[0m  \u001b[2minvariant\u001b[0m \u001b[1mWithin\u001b[0m:", stateful, StringComparison.Ordinal);
        Assert.Contains("  \u001b[32mkeeps\u001b[0m   \u001b[2minvariant\u001b[0m \u001b[1mAccounted\u001b[0m", stateful, StringComparison.Ordinal);
        Assert.Contains("\u001b[33mnot checked\u001b[0m", Colour.Paint("  invariants Within not checked: set PROPTASTIC_TLC to …"), StringComparison.Ordinal);
    }

    [Fact]
    public void An_example_and_a_saved_counterexample_are_headers_too()
    {
        Assert.Equal(
            "\u001b[1mT\u001b[0m \u001b[1;31mfailed\u001b[0m on example 2 of 3",
            Colour.Paint("T failed on example 2 of 3"));
        Assert.Equal(
            "\u001b[1mT\u001b[0m \u001b[1;31mfailed\u001b[0m on its saved counterexample (seed \u001b[36m0x2a\u001b[0m)",
            Colour.Paint("T failed on its saved counterexample (seed 0x2a)"));
        Assert.Equal(
            "\u001b[1mT\u001b[0m \u001b[1;31mfailed\u001b[0m on try 3, then passed when that input ran again (seed \u001b[36m0x2a\u001b[0m)",
            Colour.Paint("T failed on try 3, then passed when that input ran again (seed 0x2a)"));
    }

    [Fact]
    public void The_exhaustively_hint_names_the_word_to_copy() =>
        Assert.Equal(
            "\u001b[1mFee\u001b[0m \u001b[32mpassed\u001b[0m 100 tries · \u001b[2mthis draws 40 ways:\u001b[0m \u001b[36m.Exhaustively()\u001b[0m \u001b[2mchecks them all\u001b[0m",
            Colour.Paint("Fee passed 100 tries · this draws 40 ways: .Exhaustively() checks them all"));

    [Fact]
    public void Threads_show_their_columns_and_locks()
    {
        var threads = Painted(Threads);
        Assert.StartsWith("\u001b[1;31mdeadlock\u001b[0m: thread 1", threads, StringComparison.Ordinal);
        Assert.Contains("    \u001b[1mthread 1\u001b[0m                          \u001b[1mthread 2\u001b[0m\n", threads, StringComparison.Ordinal);
        Assert.Contains("\u001b[2mlocks\u001b[0m \u001b[1m\"NewYork\"\u001b[0m", threads, StringComparison.Ordinal);
        Assert.Contains("\u001b[2mwaits for\u001b[0m \u001b[1m\"NewYork\"\u001b[0m", threads, StringComparison.Ordinal);
        Assert.Contains("\u001b[2munlocks\u001b[0m \u001b[1m\"NewYork\"\u001b[0m", threads, StringComparison.Ordinal);
        Assert.Contains("\u001b[2mlocks and unlocks\u001b[0m \u001b[1m\"NewYork\"\u001b[0m\n", threads, StringComparison.Ordinal);
        Assert.Contains("\u001b[2mlocks and unlocks\u001b[0m\n", threads, StringComparison.Ordinal);
        Assert.Contains("\u001b[36m.Example(Thread(BooksStep.Move(\"NewYork\"", threads, StringComparison.Ordinal);
        Assert.StartsWith(
            "\u001b[32mpassed\u001b[0m on \u001b[1m2 threads\u001b[0m, 100 runs (\u001b[1mevery schedule with up to 2 preemptions: 4,812\u001b[0m) · no",
            Colour.Paint("passed on 2 threads, 100 runs (every schedule with up to 2 preemptions: 4,812) · no deadlock · each fits an order of its steps, one at a time"),
            StringComparison.Ordinal);
        var noOrder = Painted(NoOrder);
        Assert.StartsWith("\u001b[1;31mno order\u001b[0m of the threads'", noOrder, StringComparison.Ordinal);
        Assert.Contains("  \u001b[2mthey saw:\u001b[0m       thread 1:", noOrder, StringComparison.Ordinal);
        Assert.Contains("  \u001b[2mone at a time:\u001b[0m  withdraw(24)", noOrder, StringComparison.Ordinal);
        Assert.Contains("  \u001b[2mthe threads left:\u001b[0m  balance", noOrder, StringComparison.Ordinal);
        Assert.Contains("\u001b[1;31mbroke\u001b[0m after the threads'", noOrder, StringComparison.Ordinal);
        Assert.Contains("of thread 2 \u001b[1;31mfailed\u001b[0m: withdraw", noOrder, StringComparison.Ordinal);
    }

    [Fact]
    public void Auto_colours_where_colour_is_rendered_and_nowhere_else()
    {
        Assert.False(Colour.On(Env(), terminal: false), "a build tool's pipe: plain");
        Assert.True(Colour.On(Env(), terminal: true), "the test's own terminal");
        Assert.False(Colour.On(Env("GITHUB_ACTIONS", "true"), terminal: false), "its reports are files");
        Assert.True(Colour.On(Env("FORCE_COLOR", "1"), terminal: false));
        Assert.False(Colour.On(Env("FORCE_COLOR", "0"), terminal: true));
        Assert.False(Colour.On(Env("FORCE_COLOR", "false"), terminal: true));
        Assert.False(Colour.On(Env("NO_COLOR", "1"), terminal: true));
        Assert.False(Colour.On(Env("TERM", "dumb"), terminal: true));
        Assert.False(Colour.On(Env("NO_COLOR", "1", "FORCE_COLOR", "1"), terminal: false));
        Assert.False(Colour.On(Env("PROPTASTIC_AGENT", "1"), terminal: true), "an agent reads it plain");
        Assert.False(Colour.On(Env("PROPTASTIC_MUTANT", "m1"), terminal: true), "so does mutastic");
    }

    [Fact]
    public void The_setting_wins()
    {
        Assert.True(Colour.On(Env("PROPTASTIC_COLOR", "always", "NO_COLOR", "1"), terminal: false));
        Assert.False(Colour.On(Env("PROPTASTIC_COLOR", "never", "FORCE_COLOR", "1"), terminal: true));
        Assert.True(Colour.On(Env("PROPTASTIC_COLOR", "AUTO"), terminal: true));
    }

    [Fact]
    public void A_failure_is_painted_when_colour_is_always()
    {
        using var said = With("PROPTASTIC_COLOR", "always");
        var failure = Assert.Throws<PropertyFailedException>(
            () => Proptastic.Properties.ForAll(Proptastic.Properties.Integers()).Seed(1).Check(number => Assert.True(number < 100), "Small")).Message;
        Assert.Contains("\u001b[1mSmall\u001b[0m \u001b[1;31mfailed\u001b[0m after ", failure, StringComparison.Ordinal);
        Assert.Contains("\u001b[2mshrunk counterexample:\u001b[0m \u001b[1mnumber = 100\u001b[0m", failure, StringComparison.Ordinal);
    }

    [Fact]
    public void A_colour_said_otherwise_is_refused()
    {
        using var said = With("PROPTASTIC_COLOR", "yes");
        var refused = Assert.Throws<ArgumentException>(
            () => Proptastic.Properties.ForAll(Proptastic.Properties.Integers()).Check(number => { })).Message;
        Assert.Equal("proptastic: PROPTASTIC_COLOR is yes, and takes auto, always or never: whether what proptastic prints is in colour", refused);
    }
}
