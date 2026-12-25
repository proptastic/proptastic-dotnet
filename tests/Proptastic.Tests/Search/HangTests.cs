using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Proptastic.Choices;
using Proptastic.Running;
using Proptastic.Search;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Search;

/// <summary>
/// A search whose property hangs on one input, run as <c>fuzz</c> runs one: this assembly started
/// again, armed, for the one test, in a process of its own, which the hang ends.
/// </summary>
public class HangTests
{
    /// <summary>The variable that names the folder the armed child keeps its files in; the property runs only where it's set.</summary>
    private const string ChildFolder = "PROPTASTIC_TEST_HANG_DIR";

    private const string Property = nameof(Hangs_on_seven);

    [Fact]
    public async Task An_input_that_hangs_is_written_and_ends_the_process_with_3()
    {
        var cancelled = TestContext.Current.CancellationToken;
        var folder = Directory.CreateTempSubdirectory("proptastic-hang").FullName;
        try
        {
            using var child = Process.Start(Armed(folder))!;
            var said = child.StandardOutput.ReadToEndAsync(cancelled);
            var told = child.StandardError.ReadToEndAsync(cancelled);
            using (var patience = CancellationTokenSource.CreateLinkedTokenSource(cancelled))
            {
                // A hang the watch misses would hang this test too.
                patience.CancelAfter(TimeSpan.FromSeconds(60));
                await child.WaitForExitAsync(patience.Token);
            }
            Assert.True(child.ExitCode == Watch.Hung, $"exit {child.ExitCode}:\n{await said}{await told}");
            var hang = Assert.Single(Directory.GetFiles(Path.Combine(folder, "fuzz")));
            var text = File.ReadAllText(hang);
            Assert.EndsWith("\n", text, StringComparison.Ordinal);
            var choices = text[..^1];
            Assert.Equal("hang-" + Sha256Start(choices), Path.GetFileName(hang));
            Assert.Equal(7, Source.Replay(ChoiceSequence.Parse(choices).Choices).Draw(Digits()));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>The child's property: it hangs on 7. It runs only in the child, armed.</summary>
    [Fact]
    public void Hangs_on_seven()
    {
        var folder = Environment.GetEnvironmentVariable(ChildFolder);
        Assert.SkipWhen(folder is null, "the hanging property runs only in the process the test above starts");
        using (Settings.Within(new Dictionary<string, string> { ["PROPTASTIC_DIR"] = folder! }))
        {
            ForAll(Digits()).Check(digit =>
            {
                if (digit == 7)
                {
                    System.Threading.Thread.Sleep(System.Threading.Timeout.Infinite);
                }
            }, Property);
        }
    }

    private static Domain<int> Digits() => Integers().AtLeast(0).AtMost(9);

    /// <summary>This assembly, armed for <see cref="Hangs_on_seven"/> alone, with an input limit of 200ms.</summary>
    private static ProcessStartInfo Armed(string folder)
    {
        var started = new ProcessStartInfo("dotnet")
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var argument in (string[])[typeof(HangTests).Assembly.Location, "-method", typeof(HangTests).FullName + "." + Property])
        {
            started.ArgumentList.Add(argument);
        }
        started.Environment[Arming.Variable] = typeof(HangTests).FullName + "#" + Property;
        started.Environment[Arming.SeedVariable] = "0x5eed";
        started.Environment[Arming.InputLimitVariable] = "200";
        started.Environment[ChildFolder] = folder;
        return started;
    }

    /// <summary>The first 4 bytes of the SHA-256 of <paramref name="text"/>'s UTF-8, in lower-case hex, worked out here rather than by the library.</summary>
    private static string Sha256Start(string text)
    {
        var digest = SHA256.HashData(Encoding.UTF8.GetBytes(text));
        return Convert.ToHexString(digest, 0, 4).ToLowerInvariant();
    }
}
