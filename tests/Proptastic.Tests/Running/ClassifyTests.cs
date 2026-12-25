using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Proptastic.Report;
using Proptastic.Running;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Running;

/// <summary><c>Classify</c>: a table of what each try was, under a failure, and on a pass when asked.</summary>
public class ClassifyTests
{
    private static string Kept => Settings.Said("PROPTASTIC_DIR")!;

    private static JsonNode Event() =>
        JsonNode.Parse(File.ReadAllText(Assert.Single(Directory.GetFiles(Path.Combine(Kept, "events")))))!;

    /// <summary>What <paramref name="property"/> printed on stdout.</summary>
    private static string[] Printed(Action property)
    {
        using var @out = new StringWriter();
        using (Proptastic.Running.Printed.To(@out, TextWriter.Null))
        {
            property();
        }
        return @out.ToString().ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries);
    }

    private static void Classified() =>
        ForAll(Lists(Integers())).Seed(2).Check(xs => Classify(xs.Count == 0, "empty"), "Classified");

    [Fact]
    public void Statistics_print_under_a_failure()
    {
        var failure = Assert.Throws<PropertyFailedException>(() => ForAll(Lists(Integers())).Seed(3).Check(
            xs =>
            {
                Classify(xs.Count == 0, "empty");
                Classify(xs.Count > 5, "longer than 5");
                Assert.True(xs.Count < 3);
            },
            "Lists")).Report();
        var table = failure[(failure.IndexOf("\n\n", StringComparison.Ordinal) + 2)..].Split('\n');
        Assert.Equal("  classify         tries", table[0]);
        Assert.Matches("^  empty +[0-9]+ +[0-9]+\\.[0-9]%(  [█▏▎▍▌▋▊▉]+)?$", table[1]);
        Assert.StartsWith("  longer than 5 ", table[2], StringComparison.Ordinal);
        var statistics = Event()["statistics"]!.AsObject();
        Assert.Equal(["empty", "longer than 5"], statistics.Select(label => label.Key));
    }

    [Fact]
    public void Statistics_print_on_a_pass_only_when_asked()
    {
        Assert.Empty(Printed(Classified));
        using var said = Settings.Within(new Dictionary<string, string> { ["PROPTASTIC_DIR"] = Kept, ["PROPTASTIC_STATISTICS"] = "on" });
        var lines = Printed(Classified);
        Assert.Equal("Classified passed 100 tries", lines[0]);
        Assert.Equal("  classify    tries", lines[1]);
        Assert.Matches("^  empty +[0-9]+ +[0-9]+\\.[0-9]%  [█▏▎▍▌▋▊▉]+$", lines[2]);
        Assert.Equal((int)Event()["statistics"]!["empty"]!, int.Parse(lines[2].Split(' ', StringSplitOptions.RemoveEmptyEntries)[1], System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    public void A_label_never_held_is_counted_as_none()
    {
        var counts = new OrderedDictionary<string, int> { ["never"] = 0, ["always"] = 100 };
        Assert.Equal(
            "  classify    tries\n  never           0    0.0%\n  always        100  100.0%  ████████████████████",
            Statistics.Table(counts, 100));
    }

    [Theory]
    [InlineData(0.0, "")]
    [InlineData(5.0, "█")]
    [InlineData(6.0, "█▎")]
    [InlineData(71.0, "██████████████▎")]
    [InlineData(0.6, "▏")]
    public void A_bar_is_a_cell_for_each_five_percent_in_eighths(double share, string bar)
    {
        Assert.Equal(bar, Statistics.Bar(share));
    }

    [Fact]
    public void A_passing_tables_header_counts_the_discarded()
    {
        Assert.Equal("Money passed 1,000 tries · 4 discarded", Statistics.Passed("Money", 1000, 4));
        Assert.Equal("Money passed 1 try", Statistics.Passed("Money", 1, 0));
    }

    [Fact]
    public void A_budget_that_runs_out_says_so_on_stderr()
    {
        using var error = new StringWriter();
        using var said = Settings.Within(new Dictionary<string, string> { ["PROPTASTIC_DIR"] = Kept, ["PROPTASTIC_BUDGET"] = "1ms" });
        using (Proptastic.Running.Printed.To(TextWriter.Null, error))
        {
            ForAll(Integers()).Seed(1).Tries(1000).Check(
                number =>
                {
                    var clock = System.Diagnostics.Stopwatch.StartNew();
                    while (clock.ElapsedMilliseconds < 2)
                    {
                    }
                },
                "Slow");
        }
        Assert.Equal("proptastic: Slow passed 1 of 1,000 tries before its budget of 1ms ran out\n", error.ToString().ReplaceLineEndings("\n"));
    }
}
