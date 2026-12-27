using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Proptastic.Choices;
using Proptastic.Files;
using Proptastic.Running;
using Proptastic.Search;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Search;

/// <summary>
/// A search of a property run <c>.Exhaustively()</c> whose try ends the process, as <c>fuzz</c>
/// runs one: this assembly started again, armed, for the one test, in a process of its own. The
/// search ignores <c>.Exhaustively()</c>, as every edition's does (decision 223), and names the
/// try by the choices it ran, never by the seed and its number, so those choices replay the value
/// that crashed, however the next run draws.
/// </summary>
public class CrashTests
{
    /// <summary>The variable that names the folder the armed child keeps its files in; the property runs only where it's set.</summary>
    private const string ChildFolder = "PROPTASTIC_TEST_CRASH_DIR";

    /// <summary>What the child's property ends the process with, mid-try.</summary>
    private const int Ended = 70;

    [Fact]
    public async Task A_try_that_crashes_an_exhaustive_search_is_written_by_the_choices_that_replay_it()
    {
        var folder = Directory.CreateTempSubdirectory("proptastic-crash").FullName;
        try
        {
            var (exit, said) = await Ran(nameof(Crashes_on_seven_and_true), folder);
            Assert.True(exit == Ended, $"exit {exit}:\n{said}");
            var crash = Assert.Single(Directory.GetFiles(Path.Combine(folder, "fuzz")));
            Assert.StartsWith("crash-", Path.GetFileName(crash), StringComparison.Ordinal);
            var choices = ChoiceSequence.Parse(File.ReadAllText(crash)[..^1]);
            var replay = Source.Replay(choices.Choices);
            Assert.Equal((7, true), (replay.Draw(Digits()), replay.Draw(Booleans())));
            Assert.Equal((7, true), NextRunFirst(choices));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>The child's property: every digit and flag, the process ended on 7 and true. It runs only in the child, armed.</summary>
    [Fact]
    public void Crashes_on_seven_and_true()
    {
        var folder = Environment.GetEnvironmentVariable(ChildFolder);
        Assert.SkipWhen(folder is null, "the crashing property runs only in the process the test above starts");
        using (Settings.Within(new Dictionary<string, string> { ["PROPTASTIC_DIR"] = folder! }))
        {
            ForAll(Digits(), Booleans()).Exhaustively().Id("crashing").Check((digit, flag) =>
            {
                if (digit == 7 && flag)
                {
                    Environment.Exit(Ended);
                }
            }, nameof(Crashes_on_seven_and_true));
        }
    }

    /// <summary>
    /// The first value the property's next run tries, as fuzz leaves it: the crash's choices an
    /// entry of its corpus, under its domains as a first run describes them, and another seed.
    /// </summary>
    private static (int Digit, bool Flag) NextRunFirst(ChoiceSequence crashed)
    {
        var tried = new List<(int, bool)>();
        Exhaustive(tried, seed: 1);
        var folder = Corpus.Folder(Settings.Said("PROPTASTIC_CORPUS")!, "id.crashing");
        var domain = File.ReadAllLines(Path.Combine(folder, Corpus.Description)).Single(line => line.StartsWith("domain=", StringComparison.Ordinal));
        Corpus.Add(folder, crashed, "(7, true)", domain["domain=".Length..]);
        tried.Clear();
        Exhaustive(tried, seed: 2);
        return tried[0];
    }

    /// <summary>The child's property, run here, in this process: each value it tries added to <paramref name="tried"/>.</summary>
    private static void Exhaustive(List<(int, bool)> tried, ulong seed) =>
        ForAll(Digits(), Booleans()).Exhaustively().Id("crashing").Seed(seed).Check((digit, flag) => tried.Add((digit, flag)), "Crashing");

    private static Domain<int> Digits() => Integers().AtLeast(0).AtMost(9);

    /// <summary>What the child armed for <paramref name="property"/> ended with, and what it printed.</summary>
    private static async Task<(int Exit, string Said)> Ran(string property, string folder)
    {
        var cancelled = TestContext.Current.CancellationToken;
        using var child = Process.Start(Armed(property, folder))!;
        var said = child.StandardOutput.ReadToEndAsync(cancelled);
        var told = child.StandardError.ReadToEndAsync(cancelled);
        using (var patience = CancellationTokenSource.CreateLinkedTokenSource(cancelled))
        {
            patience.CancelAfter(TimeSpan.FromSeconds(60));
            await child.WaitForExitAsync(patience.Token);
        }
        return (child.ExitCode, await said + await told);
    }

    /// <summary>This assembly, armed for <paramref name="property"/> alone, with a seed whose draws aren't the try that crashes.</summary>
    private static ProcessStartInfo Armed(string property, string folder)
    {
        var started = new ProcessStartInfo("dotnet")
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var argument in (string[])[typeof(CrashTests).Assembly.Location, "-method", typeof(CrashTests).FullName + "." + property])
        {
            started.ArgumentList.Add(argument);
        }
        started.Environment[Arming.Variable] = typeof(CrashTests).FullName + "#" + property;
        started.Environment["PROPTASTIC_TRIES"] = "1000";
        started.Environment[Arming.SeedVariable] = "0x5eed";
        started.Environment["PROPTASTIC_CORPUS"] = Path.Combine(folder, "corpus");
        started.Environment[ChildFolder] = folder;
        return started;
    }
}
