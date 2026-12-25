using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Proptastic.Running;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Running;

/// <summary>
/// A run's statistics say how big its sized values came out: the 50th, 90th and 99th percentiles
/// of each sized draw's sizes, and of the sized values inside it (decision 100).
/// </summary>
public class SizeTableTests
{
    private static string Kept => Settings.Said("PROPTASTIC_DIR")!;

    private static JsonNode Event() =>
        JsonNode.Parse(File.ReadAllText(Assert.Single(Directory.GetFiles(Path.Combine(Kept, "events")))))!;

    private static string[] Printed(Action property)
    {
        using var @out = new StringWriter();
        using (Proptastic.Running.Printed.To(@out, TextWriter.Null))
        {
            property();
        }
        return @out.ToString().ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries);
    }

    private static SortedDictionary<int, long> Row(params (int Size, long Count)[] counts) =>
        new(counts.ToDictionary(count => count.Size, count => count.Count));

    [Fact]
    public void A_percentile_is_the_least_size_with_that_share_at_or_below()
    {
        var row = Row([.. Enumerable.Range(1, 10).Select(size => (size, 1L))]);
        Assert.Equal((5, 9, 10), (SizeTally.At(row, 50), SizeTally.At(row, 90), SizeTally.At(row, 99)));
        Assert.Equal(0, SizeTally.At(Row((0, 3)), 99));
    }

    [Fact]
    public void Each_sized_draw_and_the_sized_values_inside_it_have_a_row()
    {
        var tally = new SizeTally();
        tally.Add(
        [
            new SizeDrawn(0, false, Label.String, 4),
            new SizeDrawn(0, false, Label.String, 6),
            new SizeDrawn(0, true, Label.List, 2),
            new SizeDrawn(1, true, Label.String, 1),
        ]);
        Assert.Equal(
            [("xs", 2, 2, 2), ("strings in xs", 4, 6, 6), ("name", 1, 1, 1)],
            tally.Rows(["xs", "name"]));
        Assert.Equal("value 2 of 2", tally.Rows(["xs", null])[2].Label);
    }

    [Fact]
    public void The_table_lines_up_under_its_header()
    {
        Assert.Equal(
            "  sizes              p50   p90   p99\n  xs                   5    15    30\n  strings in xs        6    16 1,033",
            Proptastic.Report.Statistics.Sizes([("xs", 5, 15, 30), ("strings in xs", 6, 16, 1033)]));
    }

    [Fact]
    public void A_pass_prints_the_sizes_when_asked()
    {
        void Pass() => ForAll(Lists(Strings()), Strings()).Seed(0x5eed).Check((xs, name) => { }, "Sized");
        Assert.Empty(Printed(Pass));
        using var said = Settings.Within(new Dictionary<string, string> { ["PROPTASTIC_STATISTICS"] = "on" });
        var lines = Printed(Pass);
        Assert.Equal("Sized passed 100 tries", lines[0]);
        Assert.Equal("  sizes              p50   p90   p99", lines[1]);
        Assert.Matches("^  xs +[0-9]+ +[0-9]+ +[0-9]+$", lines[2]);
        Assert.Matches("^  strings in xs +[0-9]+ +[0-9]+ +[0-9]+$", lines[3]);
        Assert.Matches("^  name +[0-9]+ +[0-9]+ +[0-9]+$", lines[4]);
        Assert.Equal(["xs", "strings in xs", "name"], Event()["sizes"]!.AsObject().Select(row => row.Key));
    }

    [Fact]
    public void A_failure_with_a_classify_table_has_the_sizes_under_it()
    {
        var report = Assert.Throws<PropertyFailedException>(() => ForAll(Lists(Integers())).Seed(0x5eed).Check(
            xs =>
            {
                Classify(xs.Count == 0, "empty");
                Assert.True(xs.Count < 3);
            },
            "Classified")).Report();
        Assert.Contains("\n\n  classify ", report, StringComparison.Ordinal);
        Assert.Matches("\n\n  sizes +p50   p90   p99\n  xs +[0-9]+ +[0-9]+ +[0-9]+$", report);
        var row = Event()["sizes"]!["xs"]!.AsObject();
        Assert.Equal(["p50", "p90", "p99"], row.Select(percentile => percentile.Key));
    }

    [Fact]
    public void A_failure_without_classify_prints_no_sizes()
    {
        var report = Assert.Throws<PropertyFailedException>(
            () => ForAll(Lists(Integers())).Seed(0x5eed).Check(xs => Assert.True(xs.Count < 3), "Unclassified")).Report();
        Assert.DoesNotContain("sizes", report, StringComparison.Ordinal);
        Assert.NotNull(Event()["sizes"]);
    }

    [Fact]
    public void A_run_that_drew_nothing_sized_has_no_sizes_in_its_event()
    {
        ForAll(Integers()).Seed(1).Check(number => { }, "Unsized");
        Assert.Null(Event()["sizes"]);
    }
}
