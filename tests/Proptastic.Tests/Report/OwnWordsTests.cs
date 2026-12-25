using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json.Nodes;
using Proptastic.Running;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Report;

/// <summary>
/// What a value's own <c>ToString</c> says is escaped wherever a failure shows it, as a string's
/// text is: a language's default printing isn't trusted, so a line feed can't break a report's
/// line and U+202E can't reorder what's after it. Its quotes and backslashes stay as it wrote them.
/// </summary>
public class OwnWordsTests
{
    /// <summary>Words that break a line and reorder what follows, with a quote and a backslash in them.</summary>
    private const string Words = "top\nbottom\u202e \"C:\\\"";

    /// <summary>The words as a report shows them.</summary>
    private const string Escaped = "top\\nbottom\\u202e \"C:\\\"";

    /// <summary>A value with words of its own.</summary>
    private sealed class Worded(string words)
    {
        public override string ToString() => words;
    }

    /// <summary>A state with words of its own.</summary>
    private sealed class WordedState
    {
        public int Said { get; set; }

        public override string ToString() => Words;
    }

    private static Worded Drawn() => new(Words);

    private static string Failure(Action property) => Assert.Throws<PropertyFailedException>(property).Message;

    private static void Hidden(string report)
    {
        Assert.DoesNotContain("\u202e", report, StringComparison.Ordinal);
        Assert.DoesNotContain("top\nbottom", report, StringComparison.Ordinal);
    }

    [Fact]
    public void The_counterexample_line_escapes_a_values_own_words()
    {
        var report = Failure(() => ForAll(Elements(Drawn())).Seed(1).Check(worded => Assert.Fail("never")));
        Assert.Contains("shrunk counterexample: worded = " + Escaped + "\n", report, StringComparison.Ordinal);
        Hidden(report);
    }

    [Fact]
    public void The_stacked_form_escapes_a_values_own_words()
    {
        var report = Failure(() => ForAll(Lists(Elements(Drawn())).OfSize(4)).Seed(1).Check(words => Assert.Fail("never")));
        Assert.Contains("\n        " + Escaped + ",\n", report, StringComparison.Ordinal);
        Hidden(report);
    }

    [Fact]
    public void The_pin_line_never_holds_a_values_own_words()
    {
        var report = Failure(() => ForAll(Elements(Drawn())).Seed(0x5eed).Check(worded => Assert.Fail("never")));
        Assert.Contains("pin it: .Seed(0x5eed)  // no source form for this input", report, StringComparison.Ordinal);
        Hidden(report);
    }

    [Fact]
    public void An_events_values_and_rendered_report_escape_a_values_own_words()
    {
        Assert.Throws<PropertyFailedException>(() => ForAll(Elements(Drawn())).Seed(1).Check(worded => Assert.Fail("never")));
        var events = Path.Combine(Settings.Said("PROPTASTIC_DIR")!, "events");
        var failed = JsonNode.Parse(File.ReadAllText(Assert.Single(Directory.GetFiles(events))))!;
        Assert.Equal(Escaped, (string)failed["counterexample"]!["values"]![0]!["text"]!);
        Assert.Contains("worded = " + Escaped, (string)failed["counterexample"]!["text"]!, StringComparison.Ordinal);
        Hidden((string)failed["rendered"]!);
    }

    [Fact]
    public void A_steps_argument_and_the_state_escape_their_own_words()
    {
        var steps = Steps(() => new WordedState())
            .Step("say", Elements(Drawn()), (state, worded) => state.Said++)
            .Invariant("says nothing", state => state.Said == 0);
        var report = Failure(() => ForAll(steps).Seed(0x5eed).Check("Says"));
        Assert.Contains("say(" + Escaped + ")", report, StringComparison.Ordinal);
        Assert.Contains("← " + Escaped, report, StringComparison.Ordinal);
        Hidden(report);
    }

    [Fact]
    public void An_order_laws_warning_escapes_a_values_own_words()
    {
        var laws = new OrderLaws<Worded>(Comparer<Worded>.Create((one, other) => 0));
        laws.Check(Drawn(), Drawn(), Drawn());
        Assert.Contains("a = " + Escaped + " and b = " + Escaped, laws.Warning, StringComparison.Ordinal);
        Hidden(laws.Warning!);
    }

    [Fact]
    public void A_broken_laws_counterexample_escapes_a_values_own_words()
    {
        var report = Failure(() => ForAll(Elements(Drawn())).Seed(1).CheckOrdering(Comparer<Worded>.Create((one, other) => 1)));
        Assert.Contains(Escaped, report, StringComparison.Ordinal);
        Hidden(report);
    }
}
