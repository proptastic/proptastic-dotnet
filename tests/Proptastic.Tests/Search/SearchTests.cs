using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Proptastic.Running;
using Proptastic.Search;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Search;

/// <summary>
/// A check <c>fuzz</c> armed through <c>PROPTASTIC_FUZZ</c>: it searches in place of its tries,
/// answering in protocol 1's words, unguided here, as this assembly has no probes.
/// </summary>
[Collection(nameof(OneMap))]
public class SearchTests
{
    private static string Kept => Settings.Said("PROPTASTIC_DIR")!;

    /// <summary>The answers a search gave, each line's fields a tab between, and whether it's told to stop.</summary>
    private sealed class Heard : IAnswers
    {
        internal List<string> Lines { get; } = [];

        public bool Stopping { get; set; }

        public void Say(params string[] fields) => Lines.Add(string.Join('\t', fields));
    }

    /// <summary>What follows, armed for <paramref name="property"/>, its answers <paramref name="heard"/>, with <paramref name="said"/>.</summary>
    private static Both Armed(string property, Heard heard, params (string Variable, string Value)[] said)
    {
        var settings = new Dictionary<string, string>
        {
            ["PROPTASTIC_DIR"] = Kept,
            ["PROPTASTIC_CORPUS"] = Settings.Said("PROPTASTIC_CORPUS")!,
            [Arming.Variable] = Id(property),
            [Arming.SeedVariable] = "0x5eed",
        };
        foreach (var (variable, value) in said)
        {
            settings[variable] = value;
        }
        return new Both(Settings.Within(settings), Proptastic.Search.Armed.Answering(() => heard));
    }

    /// <summary>The id of this class's property <paramref name="name"/>, as the manifest has it.</summary>
    private static string Id(string name) => typeof(SearchTests).FullName + "#" + name;

    private sealed class Both(IDisposable first, IDisposable second) : IDisposable
    {
        public void Dispose()
        {
            second.Dispose();
            first.Dispose();
        }
    }

    [Fact]
    public void A_search_that_finds_nothing_says_how_far_it_went_and_claims_no_pass()
    {
        var heard = new Heard();
        var ran = 0;
        using (Armed("Holds", heard, ("PROPTASTIC_TRIES", "700")))
        {
            ForAll(Integers()).Allow("nondeterministic", "counts its checks").Check(_ => ran++, "Holds");
        }
        Assert.Equal(700, ran);
        Assert.Equal("STARTED\t" + Id("Holds") + "\t0", heard.Lines[0]);
        Assert.Equal("SEARCHED\t700\t700\t0\t0\t0", heard.Lines[^1]);
        var events = Path.Combine(Kept, "events");
        Assert.False(Directory.Exists(events) && Directory.EnumerateFiles(events).Any());
    }

    [Fact]
    public void A_search_ignores_exhaustively_and_searches_as_without_it()
    {
        var heard = new Heard();
        var tried = new List<int>();
        using (Armed("Every", heard, ("PROPTASTIC_TRIES", "700")))
        {
            // it ran out of values, and threw ArgumentOutOfRangeException, before it ignored the word
            ForAll(Integers().AtLeast(0).AtMost(9)).Exhaustively().Allow("nondeterministic", "counts its tries").Check(tried.Add, "Every");
        }
        Assert.Equal(700, tried.Count);
        Assert.Equal("SEARCHED\t700\t700\t0\t0\t0", heard.Lines[^1]);
    }

    [Fact]
    public void A_search_ignores_in_every_state_and_its_other_name()
    {
        foreach (var visiting in (Func<StatefulProperty<bool[]>, StatefulProperty<bool[]>>[])[
            property => property.InEveryState(on => on[0]),
            property => property.Omnistatewise(on => on[0])])
        {
            var heard = new Heard();
            var starts = 0;
            var lamp = Steps(() =>
            {
                starts++;
                return new bool[1];
            }).Step("press", on => on[0] = !on[0]);
            using (Armed("Lamp", heard, ("PROPTASTIC_TRIES", "300")))
            {
                // a lamp has two states, which twelve runs would visit
                visiting(ForAll(lamp)).Check("Lamp");
            }
            Assert.Equal("SEARCHED\t300\t300\t0\t0\t0", heard.Lines[^1]);
            Assert.True(starts >= 300, $"{starts} runs");
        }
    }

    [Fact]
    public void A_search_that_fails_a_health_check_writes_no_event()
    {
        var heard = new Heard();
        using (Armed("Hundreds", heard, ("PROPTASTIC_TRIES", "700")))
        {
            Assert.Throws<InvalidOperationException>(() => ForAll(Integers()).Check(number => Assume(number % 100 == 0), "Hundreds"));
        }
        // a search claims no pass, so it says none failed with no counterexample either (decision 218)
        var events = Path.Combine(Kept, "events");
        Assert.False(Directory.Exists(events) && Directory.EnumerateFiles(events).Any());
    }

    [Fact]
    public void A_search_that_finds_a_failure_says_its_counterexample_and_fails()
    {
        var heard = new Heard();
        using (Armed("Small", heard))
        {
            var failure = Assert.Throws<PropertyFailedException>(
                () => ForAll(Integers()).Check(number => Assert.True(number < 1000), "Small"));
            Assert.Contains("shrunk counterexample: number = 1000", failure.Message, StringComparison.Ordinal);
        }
        var found = heard.Lines[^1].Split('\t');
        Assert.Equal("FOUND", found[0]);
        var saved = Path.GetFileNameWithoutExtension(Assert.Single(Directory.GetFiles(Path.Combine(Kept, "counterexamples"))));
        Assert.Contains(found[1], File.ReadAllText(Path.Combine(Kept, "counterexamples", saved + ".txt")), StringComparison.Ordinal);
        Assert.True(int.Parse(found[2], System.Globalization.CultureInfo.InvariantCulture) > 0);
        Assert.StartsWith("PROGRESS\t", heard.Lines[^2], StringComparison.Ordinal);
    }

    [Fact]
    public void A_search_told_to_stop_ends_after_its_first_try()
    {
        var heard = new Heard { Stopping = true };
        using (Armed("Stopped", heard))
        {
            ForAll(Integers()).Check(_ => { }, "Stopped");
        }
        Assert.Equal(["STARTED\t" + Id("Stopped") + "\t0", "SEARCHED\t1\t1\t0\t0\t0"], heard.Lines);
    }

    [Fact]
    public void A_search_ends_with_its_budget()
    {
        var heard = new Heard();
        using (Armed("Budgeted", heard, ("PROPTASTIC_BUDGET", "200ms")))
        {
            ForAll(Integers()).Allow("nondeterministic", "it sleeps").Check(_ => System.Threading.Thread.Sleep(5), "Budgeted");
        }
        Assert.StartsWith("SEARCHED\t", heard.Lines[^1], StringComparison.Ordinal);
    }

    [Fact]
    public void A_property_that_fails_on_an_example_is_said_to_before_its_search()
    {
        var heard = new Heard();
        using (Armed("Pinned", heard))
        {
            Assert.Throws<PropertyFailedException>(() => ForAll(Integers()).Example(7).Check(number => Assert.NotEqual(7, number), "Pinned"));
        }
        var error = Assert.Single(heard.Lines);
        Assert.StartsWith("ERROR\tPinned failed before its search: Pinned failed on example 1 of 1", error, StringComparison.Ordinal);
    }

    [Fact]
    public void A_search_wins_over_a_replay_token_and_its_find_has_one_though_a_pin_holds_it()
    {
        var ran = 0;
        using (Armed("Found", new Heard(), ("PROPTASTIC_REPLAY", "pt1_50f2b393_1")))
        {
            var failure = Assert.Throws<PropertyFailedException>(() => ForAll(Integers()).Allow("nondeterministic", "counts its checks").Check(
                number =>
                {
                    ran++;
                    Assert.True(number < 1000);
                },
                "Found"));
            Assert.Contains("\n                 replay: PROPTASTIC_REPLAY=pt1_", failure.Message, StringComparison.Ordinal);
        }
        Assert.True(ran > 1);
    }

    [Fact]
    public void Only_the_property_named_searches()
    {
        var heard = new Heard();
        var ran = 0;
        using (Armed("Another", heard))
        {
            ForAll(Integers()).Tries(10).Allow("nondeterministic", "counts its checks").Check(_ => ran++, "Mine");
        }
        Assert.Equal(10, ran);
        Assert.Empty(heard.Lines);
    }

    [Fact]
    public void A_search_seed_that_isnt_one_is_refused()
    {
        var heard = new Heard();
        using (Armed("Seeded", heard, (Arming.SeedVariable, "5eed")))
        {
            var refused = Assert.Throws<ArgumentException>(() => ForAll(Integers()).Check(_ => { }, "Seeded"));
            Assert.Contains("PROPTASTIC_FUZZ_SEED", refused.Message, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void A_stop_is_a_line_of_its_own()
    {
        Assert.True(Stdio.Told(new MemoryStream(Encoding.UTF8.GetBytes("hello\n STOP \n"))));
        Assert.False(Stdio.Told(new MemoryStream(Encoding.UTF8.GetBytes("STOPPED\nstop\n"))));
        Assert.False(Stdio.Told(new MemoryStream()));
    }
}
