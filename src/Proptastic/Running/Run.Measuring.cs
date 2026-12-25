using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Proptastic.Files;

namespace Proptastic.Running;

/// <summary>The lines a measuring run appends: <c>PROPTASTIC_LOG</c>'s for each property, and <c>PROPTASTIC_CORPUS_MATRIX</c>'s for each corpus entry on a mutant's run.</summary>
internal sealed partial class Run
{
    /// <summary>When the run started, for the microseconds its line says it took.</summary>
    private readonly System.Diagnostics.Stopwatch running = System.Diagnostics.Stopwatch.StartNew();

    /// <summary>
    /// One line for a measuring run, where <c>PROPTASTIC_LOG</c> names a file: the test's class and
    /// method, whether counterexamples are recorded, the outcome, the tries, the corpus entries
    /// run, where the failing try came from (<c>corpus:&lt;entry&gt;</c>, else how it was drawn,
    /// or <c>-</c> on a pass), the microseconds, then the corpus key, how many entries it had and
    /// how many of them were stale.
    /// </summary>
    private void Log(string outcome, Count count, string by, (Keeping? Keeping, IReadOnlyList<Entry> Entries) corpus)
    {
        if (Setting.Log.Said() is not { } file || asked.Identity is not { } identity)
        {
            return;
        }
        string[] fields =
        [
            identity.ClassName,
            identity.Method,
            Settings.Records() ? "recording" : "-",
            outcome,
            Whole(count.Tried),
            Whole(count.Entries),
            by,
            Whole((long)running.Elapsed.TotalMicroseconds),
            asked.CorpusKey ?? "-",
            Whole(corpus.Entries.Count),
            Whole(corpus.Entries.Count(entry => corpus.Keeping?.Stale(entry) ?? false)),
        ];
        Append(file, string.Join('\t', fields) + "\n");
    }

    /// <summary>
    /// On a mutant's run that asks for it (<c>PROPTASTIC_CORPUS_MATRIX</c> names a file, and
    /// <c>PROPTASTIC_MUTANT</c> the mutant), every entry is tried against the mutant, not only up
    /// to the first that fails, and each one's outcome appended: the key, the entry, the mutant,
    /// <c>caught</c>, <c>passed</c> or <c>discarded</c>, and <c>stale</c> or <c>fresh</c>. That is
    /// the entry-by-mutant kill matrix a pruning pass keeps a minimal cover of. The run then goes on.
    /// </summary>
    private void Matrix(Keeping? keeping, IReadOnlyList<Entry> entries)
    {
        if (Setting.CorpusMatrix.Said() is not { } file || Setting.Mutant.Said() is not { } mutant || entries.Count == 0)
        {
            return;
        }
        var lines = entries.Select(entry =>
            string.Join('\t', asked.CorpusKey ?? "-", entry.Hash, mutant, Against(entry), keeping?.Stale(entry) is true ? "stale" : "fresh") + "\n");
        Append(file, string.Concat(lines));
    }

    /// <summary>How the mutant fared against <paramref name="entry"/>: <c>caught</c>, <c>discarded</c> or <c>passed</c>.</summary>
    private string Against(Entry entry)
    {
        var source = Source.Replay(entry.Choices.Choices);
        return Tried(source) is not null ? "caught" : source.Rejected is not null ? "discarded" : "passed";
    }

    private static string Whole(long count) => count.ToString(CultureInfo.InvariantCulture);

    /// <summary>Appends <paramref name="text"/> to <paramref name="file"/>: a measuring aid never fails a test.</summary>
    private static void Append(string file, string text)
    {
        try
        {
            File.AppendAllText(file, text);
        }
        catch (Exception unwritten) when (unwritten is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            // a measuring aid never fails a test
        }
    }
}
