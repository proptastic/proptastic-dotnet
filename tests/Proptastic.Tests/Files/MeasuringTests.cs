using System;
using System.Collections.Generic;
using System.IO;
using Proptastic.Choices;
using Proptastic.Files;
using Proptastic.Running;
using Xunit;
using static Proptastic.Properties;

namespace Proptastic.Tests.Files;

/// <summary><c>PROPTASTIC_LOG</c> and <c>PROPTASTIC_CORPUS_MATRIX</c>: the lines a measuring run appends.</summary>
public class MeasuringTests
{
    private const string Test = "A_measured_property";

    private const string Shape = "Integers()[0,1000]";

    private static string Kept => Settings.Said("PROPTASTIC_DIR")!;

    private static string Folder => Corpus.Folder(Settings.Said("PROPTASTIC_CORPUS")!, $"{typeof(MeasuringTests).FullName}#{Test}");

    private static string LogFile => Path.Combine(Kept, "log.tsv");

    private static string MatrixFile => Path.Combine(Kept, "matrix.tsv");

    private static IDisposable With(params string[] pairs)
    {
        var said = new Dictionary<string, string>();
        for (var index = 0; index < pairs.Length; index += 2)
        {
            said[pairs[index]] = pairs[index + 1];
        }
        return Settings.Within(said);
    }

    private static Property<int> Numbers() => ForAll(Integers().AtLeast(0).AtMost(1000)).Seed(1);

    private static string[] Fields(string file) => File.ReadAllLines(file)[^1].Split('\t');

    [Fact]
    public void A_pass_appends_its_line()
    {
        Directory.CreateDirectory(Kept);
        using var said = With("PROPTASTIC_LOG", LogFile);
        Corpus.Add(Folder, ChoiceSequence.Parse("7/1000"), "number = 7", "stale");
        Corpus.Add(Folder, ChoiceSequence.Parse("3/1000"), "number = 3", Corpus.Fingerprint(Shape));
        Numbers().Tries(20).Check(number => { }, Test);
        var fields = Fields(LogFile);
        Assert.Equal(
            ["Proptastic.Tests.Files.MeasuringTests", Test, "-", "passed", "20", "2", "-"],
            fields[..7]);
        Assert.True(long.Parse(fields[7], System.Globalization.CultureInfo.InvariantCulture) >= 0);
        Assert.Equal([$"Proptastic.Tests.Files.MeasuringTests#{Test}", "2", "1"], fields[8..]);
    }

    [Fact]
    public void A_failure_says_where_its_try_came_from()
    {
        Directory.CreateDirectory(Kept);
        using var said = With("PROPTASTIC_LOG", LogFile, "PROPTASTIC_CORPUS_RECORD", "true");
        Corpus.Add(Folder, ChoiceSequence.Parse("700/1000"), "number = 700", Corpus.Fingerprint(Shape));
        Assert.Throws<PropertyFailedException>(() => Numbers().Check(number => Assert.True(number < 600), Test));
        var fields = Fields(LogFile);
        Assert.Equal(["recording", "failed", "1", "1", "corpus:" + Corpus.Hash(ChoiceSequence.Parse("700/1000"))], fields[2..7]);
        Assert.Throws<PropertyFailedException>(() => ForAll(Integers()).Seed(1).Check(number => Assert.True(number < 100), Test));
        Assert.Equal("random", Fields(LogFile)[6]);
    }

    [Fact]
    public void A_mutants_run_tries_every_entry_against_it_and_goes_on()
    {
        Directory.CreateDirectory(Kept);
        using var said = With("PROPTASTIC_CORPUS_MATRIX", MatrixFile, "PROPTASTIC_MUTANT", "m7");
        Corpus.Add(Folder, ChoiceSequence.Parse("700/1000"), "number = 700", Corpus.Fingerprint(Shape));
        Corpus.Add(Folder, ChoiceSequence.Parse("3/1000"), "number = 3", "stale");
        Corpus.Add(Folder, ChoiceSequence.Parse("5/1000"), "number = 5", Corpus.Fingerprint(Shape));
        Assert.Throws<PropertyFailedException>(() => Numbers().Check(
            number =>
            {
                Assume(number != 5);
                Assert.True(number < 600);
            },
            Test));
        var key = $"Proptastic.Tests.Files.MeasuringTests#{Test}";
        Assert.Equal(
            [
                $"{key}\t{Corpus.Hash(ChoiceSequence.Parse("3/1000"))}\tm7\tpassed\tstale",
                $"{key}\t{Corpus.Hash(ChoiceSequence.Parse("5/1000"))}\tm7\tdiscarded\tfresh",
                $"{key}\t{Corpus.Hash(ChoiceSequence.Parse("700/1000"))}\tm7\tcaught\tfresh",
            ],
            File.ReadAllLines(MatrixFile));
    }

    [Fact]
    public void Without_a_mutant_no_matrix_is_written()
    {
        Directory.CreateDirectory(Kept);
        using var said = With("PROPTASTIC_CORPUS_MATRIX", MatrixFile);
        Corpus.Add(Folder, ChoiceSequence.Parse("3/1000"), "number = 3", Corpus.Fingerprint(Shape));
        Numbers().Tries(5).Check(number => { }, Test);
        Assert.False(File.Exists(MatrixFile));
    }

    [Fact]
    public void A_log_that_cant_be_written_fails_no_test()
    {
        using var said = With("PROPTASTIC_LOG", Path.Combine(Kept, "no", "such", "folder", "log.tsv"));
        Numbers().Tries(5).Check(number => { }, Test);
    }
}
