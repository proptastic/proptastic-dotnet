using System.Collections.Generic;
using System.IO;
using Proptastic.Running;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Files;

/// <summary>A failure's counterexample, saved and replayed first by the next run, until it passes.</summary>
public class SavedTests
{
    private static string Kept => Settings.Said("PROPTASTIC_DIR")!;

    private static string[] SavedFiles() =>
        Directory.Exists(Path.Combine(Kept, "counterexamples")) ? Directory.GetFiles(Path.Combine(Kept, "counterexamples")) : [];

    private static string Failure(int limit, ulong seed) =>
        Assert.Throws<PropertyFailedException>(
            () => ForAll(Integers()).Seed(seed).Check(number => Assert.True(number < limit), "A_failure_is_replayed")).Report();

    [Fact]
    public void A_failure_is_saved_and_replayed_first_by_the_next_run()
    {
        var first = Failure(100, 0x5eed).Split('\n');
        Assert.Single(SavedFiles());
        var again = Failure(100, 0x1).Split('\n');
        Assert.Equal("A_failure_is_replayed failed on its saved counterexample (seed 0x5eed)", again[0]);
        Assert.Equal(first[1..], again[1..^1]);
        Assert.StartsWith("                 replay: PROPTASTIC_REPLAY=pt1_", again[^1], System.StringComparison.Ordinal);
    }

    [Fact]
    public void The_file_names_the_property_and_holds_its_id_seed_and_choices()
    {
        Failure(100, 0x5eed);
        var file = Assert.Single(SavedFiles());
        Assert.StartsWith("Proptastic.Tests.Files.SavedTests_A_failure_is_replayed-", Path.GetFileName(file), System.StringComparison.Ordinal);
        var lines = File.ReadAllText(file).Split('\n');
        Assert.Matches("^id=c[0-9a-f]{8}$", lines[0]);
        Assert.Equal(("seed=24301", "choices=199/4294967295", ""), (lines[1], lines[2], lines[3]));
    }

    [Fact]
    public void A_saved_counterexample_that_passes_is_deleted_and_the_tries_go_on()
    {
        Failure(100, 0x5eed);
        var tried = new List<int>();
        ForAll(Integers()).Seed(1).Tries(3).Allow("nondeterministic", "counts its checks").Check(tried.Add, "A_failure_is_replayed");
        Assert.Empty(SavedFiles());
        Assert.Equal(4, tried.Count);
        Assert.Equal(100, tried[0]);
    }

    [Fact]
    public void A_saved_counterexample_that_fails_again_keeps_its_id()
    {
        Failure(100, 0x5eed);
        var id = File.ReadAllLines(Assert.Single(SavedFiles()))[0];
        Failure(100, 0x1);
        Assert.Equal(id, File.ReadAllLines(Assert.Single(SavedFiles()))[0]);
    }

    [Fact]
    public void PROPTASTIC_REPLAY_false_neither_replays_nor_saves()
    {
        Failure(100, 0x5eed);
        var saved = File.ReadAllText(Assert.Single(SavedFiles()));
        using (Settings.Within(new Dictionary<string, string> { ["PROPTASTIC_DIR"] = Kept, ["PROPTASTIC_REPLAY"] = "false" }))
        {
            Assert.StartsWith("A_failure_is_replayed failed after ", Failure(50, 0x1), System.StringComparison.Ordinal);
        }
        Assert.Equal(saved, File.ReadAllText(Assert.Single(SavedFiles())));
    }

    [Fact]
    public void A_file_proptastic_cant_read_counts_as_none_saved()
    {
        Failure(100, 0x5eed);
        File.WriteAllText(Assert.Single(SavedFiles()), "format=2\n");
        Assert.StartsWith("A_failure_is_replayed failed after ", Failure(100, 0x1), System.StringComparison.Ordinal);
    }

    [Fact]
    public void A_folder_that_cant_be_written_fails_no_test()
    {
        var blocked = Path.Combine(Kept, "blocked");
        Directory.CreateDirectory(Kept);
        File.WriteAllText(blocked, "a file where a folder should be");
        using var said = Settings.Within(new Dictionary<string, string> { ["PROPTASTIC_DIR"] = blocked });
        Assert.StartsWith("A_failure_is_replayed failed after ", Failure(100, 0x5eed), System.StringComparison.Ordinal);
        ForAll(Integers()).Tries(1).Check(_ => { }, "A_failure_is_replayed");
    }
}
