// What the library's builds must do alike, written by each: .NET 10's under xUnit (BuildsTests),
// .NET Standard 2.1's on .NET 10 (`just test-portable`) and in Unity's editor, on Mono
// (unity/tests). So it's the C# Unity compiles, C# 9, and calls no assertion library's words.
#pragma warning disable IDE0161, IDE0028, IDE0090, IDE0300, IDE0301, IDE0303, IDE0305, IDE0057, IDE0056, CA1861, SYSLIB1045
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Proptastic.Modelling;
using Proptastic.Report;
using Proptastic.Running;
using static Proptastic.Properties;

namespace Proptastic.Tests.Builds
{
    /// <summary>
    /// The transcript both builds must write, transcript.txt: what each domain draws and its choices
    /// from the same seeds, what a failure prints and how it shrinks, and the events, manifest and
    /// model JSON a run writes, byte for byte.
    /// </summary>
    public static class Transcript
    {
        private const int Seeds = 40;

        private static readonly Regex RunsOwn = new Regex("\"(?<field>run|started|durationMs|path)\":(?<value>\"[^\"]*\"|[0-9]+)");

        public enum Side
        {
            Buy,
            Sell,
        }

        /// <summary>The transcript as this build writes it, its lines ended by \n.</summary>
        public static string Write()
        {
            var transcript = new StringBuilder();
            Draws(transcript);
            var folder = Path.Combine(Path.GetTempPath(), "proptastic-transcript-" + Guid.NewGuid().ToString("N"));
            try
            {
                using (Settings.Within(SettingsIn(folder)))
                {
                    Failures(transcript, Path.Combine(folder, "run"));
                }
            }
            finally
            {
                if (Directory.Exists(folder))
                {
                    Directory.Delete(folder, true);
                }
            }
            ModelLines(transcript);
            return transcript.ToString();
        }

        /// <summary>The settings the failures run under: their files in <paramref name="folder"/>, as wide wherever they run.</summary>
        private static Dictionary<string, string> SettingsIn(string folder) => new()
        {
            ["PROPTASTIC_DIR"] = Path.Combine(folder, "run"),
            ["PROPTASTIC_CORPUS"] = Path.Combine(folder, "corpus"),
            // as wide wherever it runs: a terminal's COLUMNS would stack a report's facts
            ["COLUMNS"] = "100",
        };

        /// <summary>A transcript as this build reads it, its lines ended by \n whatever wrote it, and only its own of the lines a build writes alone (Own).</summary>
        public static string Read(string file) => Own(File.ReadAllText(file).Replace("\r\n", "\n"));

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

        private static void Failures(StringBuilder transcript, string kept)
        {
            Failed(transcript, kept, () => ForAll(Lists(Integers<int>())).Seed(0x5eed).Check(TooMuch));
            Failed(transcript, kept, () => ForAll(Doubles(), Doubles()).Seed(0x5eed).Check(NotUndone));
            Failed(transcript, kept, () => ForAll(Any<Order>()).Seed(0x5eed).Check(TooDear));
            Failed(transcript, kept, () => ForAll(Strings()).Seed(0x5eed).Check(Reversed));
            Failed(transcript, kept, () => ForAll(Decimals().Places(2)).Seed(0x5eed).Check(Rounded));
            Failed(transcript, kept, () => ForAll(Spending()).Seed(0x5eed).Check());
            Failed(transcript, kept, () => ForAll(Integers<int>()).Seed(0x5eed).Check(number => { }));
            transcript.Append("== manifest\n").Append(Normalised(Read(Path.Combine(kept, "properties.json"))));
        }

        /// <summary>Throws unless the sum of <paramref name="numbers"/> is under a thousand.</summary>
        private static void TooMuch(List<int> numbers)
        {
            if (numbers.Sum(number => (long)number) >= 1000)
            {
                throw new InvalidOperationException("too much");
            }
        }

        /// <summary>Throws unless adding <paramref name="second"/> to <paramref name="first"/> is undone by taking it away.</summary>
        private static void NotUndone(double first, double second)
        {
            if (!first.Equals(first + second - second))
            {
                throw new InvalidOperationException("not undone");
            }
        }

        /// <summary>Throws unless <paramref name="order"/> costs under a hundred.</summary>
        private static void TooDear(Order order)
        {
            if (order.Quantity * order.Price >= 100)
            {
                throw new InvalidOperationException("too dear");
            }
        }

        /// <summary>Throws unless <paramref name="text"/> holds no right-to-left override.</summary>
        private static void Reversed(string text)
        {
            if (text.Contains('\u202e'))
            {
                throw new InvalidOperationException("reversed");
            }
        }

        /// <summary>Throws unless <paramref name="amount"/> times three, divided by three, is itself.</summary>
        private static void Rounded(decimal amount)
        {
            if (amount * 3 / 3 != amount)
            {
                throw new InvalidOperationException("rounded");
            }
        }

        private static void Failed(StringBuilder transcript, string kept, Action property)
        {
            transcript.Append("== failure\n");
            try
            {
                property();
                transcript.Append("passed\n");
            }
            catch (PropertyFailedException failure)
            {
                transcript.Append(failure.Message.Replace("\r\n", "\n")).Append('\n');
            }
            transcript.Append("== its event\n").Append(Normalised(Read(Directory.GetFiles(Path.Combine(kept, "events")).Single())));
        }

        private static Steps<Purse> Spending() =>
            Steps(() => new Purse())
                .Step("pay", Integers<long>().AtLeast(0).AtMost(500), (purse, cents) => purse.Cents += cents)
                .Step("spend", FromState((Purse purse) => Integers<long>().AtLeast(1).AtMost(purse.Cents + 1)), (purse, cents) => purse.Cents -= cents)
                .Invariant("never in debt", purse => purse.Cents >= 0);

        /// <summary>A file as it reads but for what differs from run to run, its run's id, when it started and how long it took, and the source's path in its project.</summary>
        private static string Normalised(string text) =>
            RunsOwn.Replace(text, match => "\"" + match.Groups["field"].Value + "\":_");

        /// <summary>What starts a line only one build writes.</summary>
        private static readonly string[] Tags = { "[net10] ", "[portable] " };

        /// <summary>
        /// <paramref name="transcript"/> as this build reads it. A line only one build writes,
        /// where the builds differ as the contract registers, starts with that build's name,
        /// <c>[net10] </c> or <c>[portable] </c>, beside the other's: a pin of a collection, which
        /// .NET Standard 2.1 writes as C# 9 makes it. Here, below the properties that fail, so
        /// the lines the transcript names them by stay put.
        /// </summary>
        private static string Own(string transcript)
        {
            var own = "[" + Build + "] ";
            var lines = transcript.Split('\n')
                .Where(line => line.StartsWith(own, StringComparison.Ordinal) || !Tags.Any(tag => line.StartsWith(tag, StringComparison.Ordinal)))
                .Select(line => line.StartsWith(own, StringComparison.Ordinal) ? line.Substring(own.Length) : line);
            return string.Join("\n", lines);
        }

        /// <summary>The build this is: <c>portable</c> for the .NET Standard 2.1 build, Unity's, else <c>net10</c>.</summary>
        public static string Build =>
            typeof(Properties).Assembly.GetCustomAttributes(typeof(System.Runtime.Versioning.TargetFrameworkAttribute), false)
                .Cast<System.Runtime.Versioning.TargetFrameworkAttribute>()
                .Any(framework => framework.FrameworkName.StartsWith(".NETStandard", StringComparison.Ordinal))
                ? "portable"
                : "net10";

        private static void ModelLines(StringBuilder transcript)
        {
            transcript.Append("== model json\n");
            // a lone surrogate made as the program runs, as a drawn one is: IL2CPP keeps a string
            // literal as UTF-8, where a lone surrogate is U+FFFD
            var lone = new string((char)0xD800, 1);
            var values = new object?[]
            {
                0, -1L, ulong.MaxValue, 1.5, -0.0, double.Epsilon, 1e21, 1.0f / 3, 12.50m, "a\u0001\"\\\u2028😀" + lone,
                new DateTime(2024, 2, 29, 13, 45, 0), TimeSpan.FromMinutes(90), Guid.Empty, Side.Sell,
                new List<int> { 1, 2 }, new Dictionary<string, int> { ["b"] = 1, ["a"] = 2 },
                new Order("sku", 2, 9.99m, new List<byte> { 1 }, Guid.Empty),
            };
            foreach (var value in values)
            {
                var written = Written.Of(value);
                transcript.Append(written.Line).Append('\n').Append(written.Shown).Append('\n');
            }
        }

        public sealed class Purse
        {
            public long Cents { get; set; }
        }

        public record Order(string Sku, int Quantity, decimal Price, List<byte> Notes, Guid Id);
    }
}
