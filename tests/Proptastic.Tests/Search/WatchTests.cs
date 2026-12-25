using System;
using System.Collections.Generic;
using System.IO;
using Proptastic.Running;
using Proptastic.Search;
using Xunit;

namespace Proptastic.Tests.Search;

/// <summary>
/// <see cref="Watch"/>, its clock and its exit a test's own, so an input runs past its limit
/// without waiting for it.
/// </summary>
public sealed class WatchTests : IDisposable
{
    private static readonly TimeSpan Limit = TimeSpan.FromMilliseconds(500);

    private readonly string folder = Directory.CreateTempSubdirectory("proptastic-watch").FullName;
    private readonly List<int> exits = [];
    private TimeSpan now = TimeSpan.FromSeconds(10);

    public void Dispose() => Directory.Delete(folder, recursive: true);

    private Watch Watch() => new(folder, Limit, () => now, exits.Add);

    private string[] Hangs() =>
        Directory.Exists(Path.Combine(folder, "fuzz")) ? Directory.GetFiles(Path.Combine(folder, "fuzz")) : [];

    [Fact]
    public void An_input_past_its_limit_is_written_by_its_choices_and_ends_the_process_with_3()
    {
        var watch = Watch();
        watch.Started(() => "7/9 0/1");
        now += Limit + TimeSpan.FromMilliseconds(1);
        Assert.True(watch.Look());
        Assert.Equal([3], exits);
        // The hash is the first 4 bytes of the text's SHA-256, as decision 70 and Java's worker have it.
        var hang = Assert.Single(Hangs());
        Assert.Equal("hang-69b54c95", Path.GetFileName(hang));
        Assert.Equal("7/9 0/1\n", File.ReadAllText(hang));
    }

    [Fact]
    public void An_input_within_its_limit_is_left_to_run_and_its_choices_never_copied()
    {
        var watch = Watch();
        var copies = 0;
        watch.Started(() =>
        {
            copies++;
            return "1/1";
        });
        now += Limit;
        Assert.False(watch.Look());
        Assert.Equal(0, copies);
        Assert.Empty(exits);
    }

    [Fact]
    public void No_input_is_watched_between_inputs()
    {
        var watch = Watch();
        Assert.False(watch.Look());
        watch.Started(() => "1/1");
        watch.Ended();
        now += Limit * 10;
        Assert.False(watch.Look());
        Assert.Empty(exits);
        Assert.Empty(Hangs());
    }

    [Fact]
    public void A_copy_that_tears_names_nothing_and_is_taken_again_at_the_next_look()
    {
        var watch = Watch();
        var copies = 0;
        watch.Started(() => ++copies == 1 ? throw new InvalidOperationException("a choice was drawn as the choices were copied") : "3/4");
        now += Limit * 2;
        Assert.False(watch.Look());
        Assert.Empty(exits);
        Assert.Empty(Hangs());
        Assert.True(watch.Look());
        Assert.Equal([3], exits);
        Assert.Equal("3/4\n", File.ReadAllText(Assert.Single(Hangs())));
    }

    [Fact]
    public void A_source_copies_the_choices_drawn_so_far()
    {
        var source = Source.Replay([new Proptastic.Choices.Choice(7, 9), new Proptastic.Choices.Choice(1, 1)]);
        Assert.Equal("", source.Copied().Text);
        source.Draw(Properties.Integers().AtLeast(0).AtMost(9));
        Assert.Equal(source.Choices.Text, source.Copied().Text);
    }

    [Fact]
    public void An_input_may_run_a_second_unless_the_environment_says()
    {
        using (Settings.Within(new Dictionary<string, string> { [Arming.Variable] = "a#b" }))
        {
            Assert.Equal(TimeSpan.FromSeconds(1), Arming.Read()!.InputLimit);
        }
        using (Settings.Within(new Dictionary<string, string> { [Arming.Variable] = "a#b", [Arming.InputLimitVariable] = "250" }))
        {
            Assert.Equal(TimeSpan.FromMilliseconds(250), Arming.Read()!.InputLimit);
        }
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-3")]
    [InlineData("1.5")]
    [InlineData("1s")]
    public void A_limit_that_isnt_whole_milliseconds_above_0_is_refused(string said)
    {
        using (Settings.Within(new Dictionary<string, string> { [Arming.Variable] = "a#b", [Arming.InputLimitVariable] = said }))
        {
            var refused = Assert.Throws<ArgumentException>(() => Arming.Read());
            Assert.Contains(Arming.InputLimitVariable + " is " + said, refused.Message, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void A_tests_own_search_is_never_watched()
    {
        using (Settings.Within(new Dictionary<string, string> { [Arming.Variable] = "a#b" }))
        using (Armed.Answering(() => new Unheard()))
        {
            Assert.Null(Armed.Taken("a#b")!.Watching(folder));
        }
    }

    [Fact]
    public void An_input_isnt_timed_while_what_runs_has_a_deadline_of_its_own()
    {
        var watch = Watch();
        watch.Started(() => "1/9");
        using (watch.Untimed())
        {
            now += Limit * 10;
            Assert.False(watch.Look());
        }
        Assert.False(watch.Look());
        now += Limit + TimeSpan.FromMilliseconds(1);
        Assert.True(watch.Look());
        Assert.Equal([3], exits);
    }

    [Fact]
    public void An_input_untimed_before_stays_untimed_after()
    {
        var watch = Watch();
        watch.Started(() => "1/9");
        using (watch.Untimed())
        {
            watch.Untimed().Dispose();
            now += Limit * 10;
            Assert.False(watch.Look());
        }
        watch.Ended();
        using (watch.Untimed())
        {
            watch.Started(() => "2/9");
        }
        now += Limit * 10;
        Assert.True(watch.Look());
        Assert.Equal("2/9\n", File.ReadAllText(Assert.Single(Hangs())));
    }

    [Fact]
    public void A_replay_is_named_by_the_choices_it_replays_and_a_fresh_input_by_what_it_has_drawn()
    {
        var replay = Source.Replay([new Proptastic.Choices.Choice(7, 9), new Proptastic.Choices.Choice(1, 1)]);
        Assert.Equal("7/9 1/1", replay.Naming().Text);
        var fresh = Source.Random(5);
        Assert.Equal("", fresh.Naming().Text);
        fresh.Draw(Properties.Integers().AtLeast(0).AtMost(9));
        Assert.Equal(fresh.Choices.Text, fresh.Naming().Text);
        Assert.NotEqual("", fresh.Naming().Text);
    }

    [Fact]
    public void An_input_running_as_the_process_ends_is_written_as_a_crash()
    {
        var watch = Watch();
        Assert.False(watch.Crashed());
        watch.Started(() => "5/9");
        Assert.True(watch.Crashed());
        Assert.Equal("crash-" + Proptastic.Files.FileNames.Hex("5/9", 4), Path.GetFileName(Assert.Single(Hangs())));
        watch.Ended();
        Assert.False(watch.Crashed());
    }

    [Fact]
    public void A_hang_is_no_crash_as_it_ends_the_process()
    {
        var watch = Watch();
        watch.Started(() => "5/9");
        now += Limit * 2;
        Assert.True(watch.Look());
        Assert.False(watch.Crashed());
        Assert.StartsWith("hang-", Path.GetFileName(Assert.Single(Hangs())), StringComparison.Ordinal);
    }

    private sealed class Unheard : IAnswers
    {
        public bool Stopping => false;

        public void Say(params string[] fields)
        {
        }
    }
}
