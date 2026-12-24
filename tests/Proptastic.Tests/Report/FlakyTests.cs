using System;
using System.IO;
using System.Text.Json.Nodes;
using Proptastic.Running;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Report;

/// <summary>
/// A failing input replayed once before it's shrunk: one that passes when it runs again is flaky,
/// said so in its header and a <c>!</c> line, and not shrunk (decisions 18 and 118).
/// </summary>
public class FlakyTests
{
    private const string Name = "A_flaky_failure";

    private static readonly string[] Warning =
    [
        "  ! flaky: the same input passed and failed, so the result depends on more than the input:",
        "    time, shared state, threads or iteration order. A pinned example will be flaky too.",
    ];

    private static string Kept => Settings.Said("PROPTASTIC_DIR")!;

    /// <summary>A property over 0 to 9, seeded 1, whose check fails only on its first call.</summary>
    private static string FailsOnce()
    {
        var calls = 0;
        return Assert.Throws<PropertyFailedException>(() => ForAll(Integers().AtLeast(0).AtMost(9)).Seed(1).Tries(5).Check(
            digit =>
            {
                calls++;
                Assert.True(calls > 1, $"digit {digit}");
            },
            Name)).Report();
    }

    /// <summary>The property's event: its last, as each replaces the one before.</summary>
    private static JsonNode LastEvent() => JsonNode.Parse(File.ReadAllText(Assert.Single(Directory.GetFiles(Path.Combine(Kept, "events")))))!;

    [Fact]
    public void A_flaky_failure_is_said_saved_as_found_and_not_shrunk()
    {
        var lines = FailsOnce().Split('\n');
        Assert.Equal($"{Name} failed on try 1, then passed when that input ran again (seed 0x1)", lines[0]);
        Assert.StartsWith("  counterexample: ", lines[1], StringComparison.Ordinal);
        Assert.DoesNotContain(lines, line => line.Contains("fails for any", StringComparison.Ordinal));
        Assert.Equal(Warning, lines[^2..]);
        var failed = LastEvent();
        Assert.Equal((true, false, 0, 1), ((bool)failed["flaky"]!, (bool)failed["shrunk"]!, (int)failed["shrinkSteps"]!, (int)failed["tries"]!));
    }

    [Fact]
    public void A_saved_counterexample_that_fails_then_passes_is_flaky_too()
    {
        var first = FailsOnce().Split('\n');
        var again = FailsOnce().Split('\n');
        Assert.Equal($"{Name} failed on its saved counterexample, then passed when it ran again (seed 0x1)", again[0]);
        Assert.Equal(first[1], again[1]);
        Assert.Equal(Warning, again[^2..]);
        Assert.True((bool)LastEvent()["flaky"]!);
    }

    [Fact]
    public void A_failure_that_fails_again_is_shrunk_and_not_flaky()
    {
        var failure = Assert.Throws<PropertyFailedException>(
            () => ForAll(Integers()).Seed(1).Check(number => Assert.True(number < 100), Name)).Report();
        Assert.StartsWith($"{Name} failed after ", failure, StringComparison.Ordinal);
        Assert.Contains("\n  shrunk counterexample: number = 100", failure, StringComparison.Ordinal);
        Assert.DoesNotContain("! flaky", failure, StringComparison.Ordinal);
        Assert.False((bool)LastEvent()["flaky"]!);
    }
}
