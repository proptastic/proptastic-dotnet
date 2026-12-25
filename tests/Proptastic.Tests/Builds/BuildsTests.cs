using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Proptastic.Modelling;
using Proptastic.Report;
using Proptastic.Running;
using Proptastic.Tests.Isolation;
using Xunit;
using static Proptastic.Properties;
using static Proptastic.Tests.Contract.Contract;

namespace Proptastic.Tests.Builds;

/// <summary>
/// The library's two builds, .NET 10's and .NET Standard 2.1's (Unity's), held to one transcript,
/// transcript.txt: what each domain draws and its choices from the same seeds, what a failure
/// prints and how it shrinks, and the events, manifest and model JSON a run writes, byte for
/// byte. `just test` checks .NET 10's build against it and `just test-portable` the other's, so the
/// two draw, shrink and write alike. Where it differs, the build's own is in
/// build/transcript-&lt;build&gt;.txt to read the diff against.
/// </summary>
public partial class BuildsTests
{
#if PROPTASTIC_PORTABLE
    private const string Build = "portable";
#else
    private const string Build = "net10";
#endif

    private const int Seeds = 40;

    public record Order(string Sku, int Quantity, decimal Price, List<byte> Notes, Guid Id);

    public enum Side
    {
        Buy,
        Sell,
    }

    private sealed class Purse
    {
        public long Cents { get; set; }
    }

    [Fact]
    public void Both_builds_draw_shrink_and_write_as_the_transcript_says()
    {
        var transcript = new StringBuilder();
        Draws(transcript);
        Failures(transcript);
        ModelLines(transcript);
        var wanted = File.ReadAllText(PathOf("tests/Proptastic.Tests/Builds/transcript.txt")).ReplaceLineEndings("\n");
        var written = transcript.ToString();
        if (written != wanted)
        {
            var mine = PathOf($"tests/Proptastic.Tests/bin/transcript-{Build}.txt");
            File.WriteAllText(mine, written);
            Assert.Fail($"the {Build} build's transcript differs from transcript.txt: read the diff with {mine}");
        }
    }

    private static void Draws(StringBuilder transcript)
    {
        Drawn(transcript, "Integers<int>()", Integers<int>());
        Drawn(transcript, "Integers<long>().AtLeast(-3).AtMost(1000)", Integers<long>().AtLeast(-3).AtMost(1000));
        Drawn(transcript, "Integers<byte>()", Integers<byte>());
        Drawn(transcript, "Integers<nint>()", Integers<nint>());
        Drawn(transcript, "Integers<ulong>()", Integers<ulong>());
        Drawn(transcript, "Doubles()", Doubles());
        Drawn(transcript, "Doubles().AtLeast(0.5).AtMost(2)", Doubles().AtLeast(0.5).AtMost(2));
        Drawn(transcript, "Floats()", Floats());
        Drawn(transcript, "Decimals()", Decimals());
        Drawn(transcript, "BigIntegers()", BigIntegers());
        Drawn(transcript, "Strings()", Strings());
        Drawn(transcript, "Lists(Integers<short>())", Lists(Integers<short>()));
        Drawn(transcript, "Uuids()", Uuids());
        Drawn(transcript, "DateTimes()", DateTimes());
        Drawn(transcript, "Durations()", Durations());
        Drawn(transcript, "Instants()", Instants());
        Drawn(transcript, "Any<Order>()", Any<Order>());
        Drawn(transcript, "Any<Side>()", Any<Side>());
        // Dates() and Times() take the same choices on both, but print as their own types
        Chosen(transcript, "Dates()", Dates());
        Chosen(transcript, "Times()", Times());
    }

    private static void Drawn<T>(StringBuilder transcript, string word, Domain<T> domain)
    {
        transcript.Append("== ").Append(word).Append('\n');
        for (var seed = 0UL; seed < Seeds; seed++)
        {
            var source = Source.Random(0x5eed + seed);
            var value = source.Draw(domain);
            transcript.Append(Shown.Of(value).Flat).Append("  <- ").Append(source.Choices.Text).Append('\n');
        }
    }

    private static void Chosen<T>(StringBuilder transcript, string word, Domain<T> domain)
    {
        transcript.Append("== ").Append(word).Append(" (choices)\n");
        for (var seed = 0UL; seed < Seeds; seed++)
        {
            var source = Source.Random(0x5eed + seed);
            source.Draw(domain);
            transcript.Append(source.Choices.Text).Append('\n');
        }
    }

    private static void Failures(StringBuilder transcript)
    {
        using var own = OwnFoldersAttribute.Fresh();
        Failed(transcript, () => ForAll(Lists(Integers<int>())).Seed(0x5eed).Check(numbers => Assert.True(numbers.Sum(number => (long)number) < 1000)));
        Failed(transcript, () => ForAll(Doubles(), Doubles()).Seed(0x5eed).Check((first, second) => Assert.Equal(first, first + second - second)));
        Failed(transcript, () => ForAll(Any<Order>()).Seed(0x5eed).Check(order => Assert.True(order.Quantity * order.Price < 100)));
        Failed(transcript, () => ForAll(Strings()).Seed(0x5eed).Check(text => Assert.DoesNotContain("\u202e", text, StringComparison.Ordinal)));
        Failed(transcript, () => ForAll(Decimals().Places(2)).Seed(0x5eed).Check(amount => Assert.True(amount * 3 / 3 == amount)));
        Failed(transcript, () => ForAll(Spending()).Seed(0x5eed).Check());
        Failed(transcript, () => ForAll(Integers<int>()).Seed(0x5eed).Check(number => Assert.Equal(number, number)));
        transcript.Append("== manifest\n").Append(Normalised(File.ReadAllText(Path.Combine(Kept, "properties.json"))));
    }

    private static string Kept => Settings.Said("PROPTASTIC_DIR")!;

    private static void Failed(StringBuilder transcript, Action property)
    {
        transcript.Append("== failure\n");
        try
        {
            property();
            transcript.Append("passed\n");
        }
        catch (PropertyFailedException failure)
        {
            transcript.Append(failure.Message.ReplaceLineEndings("\n")).Append('\n');
        }
        transcript.Append("== its event\n").Append(Normalised(File.ReadAllText(Assert.Single(Directory.GetFiles(Path.Combine(Kept, "events"))))));
    }

    private static Steps<Purse> Spending() =>
        Steps(() => new Purse())
            .Step("pay", Integers<long>().AtLeast(0).AtMost(500), (purse, cents) => purse.Cents += cents)
            .Step("spend", FromState((Purse purse) => Integers<long>().AtLeast(1).AtMost(purse.Cents + 1)), (purse, cents) => purse.Cents -= cents)
            .Invariant("never in debt", purse => purse.Cents >= 0);

    /// <summary>A file as it reads but for what differs from run to run: its run's id, when it started and how long it took.</summary>
    private static string Normalised(string text) =>
        RunsOwn().Replace(text.ReplaceLineEndings("\n"), match => $"\"{match.Groups["field"].Value}\":_");

    [GeneratedRegex("\"(?<field>run|started|durationMs)\":(?<value>\"[^\"]*\"|[0-9]+)")]
    private static partial Regex RunsOwn();

    private static void ModelLines(StringBuilder transcript)
    {
        transcript.Append("== model json\n");
        object?[] values =
        [
            0, -1L, ulong.MaxValue, 1.5, -0.0, double.Epsilon, 1e21, 1.0f / 3, 12.50m, "a\u0001\"\\\u2028😀\ud800",
            new DateTime(2024, 2, 29, 13, 45, 0), TimeSpan.FromMinutes(90), Guid.Empty, Side.Sell,
            new List<int> { 1, 2 }, new Dictionary<string, int> { ["b"] = 1, ["a"] = 2 }, new Order("sku", 2, 9.99m, [1], Guid.Empty),
        ];
        foreach (var value in values)
        {
            var written = Written.Of(value);
            transcript.Append(written.Line).Append('\n').Append(written.Shown).Append('\n');
        }
    }
}
