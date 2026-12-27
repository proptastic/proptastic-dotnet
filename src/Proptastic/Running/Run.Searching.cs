using System;
using System.Collections.Generic;
using System.Diagnostics;
using Proptastic.Choices;
using Proptastic.Files;
using Proptastic.Search;

namespace Proptastic.Running;

/// <summary>
/// A run <c>fuzz</c> armed to search (decision 69): its examples and saved counterexample first,
/// as any run's, then inputs drawn in place of the tries until the search ends, answering in
/// protocol 1's words. A failure is shrunk, saved and reported as any other; else no pass is
/// claimed and no pass's event written, as a search proves nothing a pass says.
/// </summary>
internal sealed partial class Run
{
    /// <summary>The most inputs a search keeps for a property unless <c>PROPTASTIC_FUZZ_KEEP</c> says (decision 99).</summary>
    private const int KeptByDefault = 1000;

    /// <summary>The choices the last try drew, as far as it drew them.</summary>
    private Choice[] lastDrawn = [];

    /// <summary>Where the last try's draws that can fit a value took their choices, where a guided search asked.</summary>
    private List<Fit>? lastFits;

    /// <summary>Whether a try keeps where its draws that can fit a value took their choices: a guided search's.</summary>
    private bool fitting;

    /// <summary>Whether the run's failure was found and reported, not a run that gave up.</summary>
    private bool reported;

    /// <summary>The watch on the search's inputs, for a hang: the process's own search's, once it's started.</summary>
    private Watch? watching;

    /// <summary>The id of the counterexample the run saved, where it keeps files.</summary>
    private string? foundId;

    /// <summary>The property's id, as the manifest has it and <c>PROPTASTIC_FUZZ</c> names it.</summary>
    private string SearchedId => asked.Identity?.Id ?? asked.Test;

    /// <summary>Runs <paramref name="before"/>, a part of the run before its search, saying <c>ERROR</c> where it fails.</summary>
    private void Before(Armed? armed, Action before)
    {
        try
        {
            before();
        }
        catch (PropertyFailedException failure) when (armed is not null)
        {
            armed.FailedBefore(asked.Shown, failure.Message);
            throw;
        }
    }

    /// <summary>
    /// Searches until <c>PROPTASTIC_TRIES</c>, where it says, the budget, or a <c>STOP</c> ends it;
    /// <c>FOUND</c> and the failure thrown where an input fails, else <c>SEARCHED</c>. However
    /// short the budget, one try runs.
    /// </summary>
    private void Search(Armed armed, Trial trial)
    {
        var folder = trial.Keeping?.FuzzFolder;
        armed.Started(asked.Tests, folder is null ? [] : FuzzKept.Read(folder));
        watching = armed.Watching(trial.Keeping?.Folder ?? Folders.Kept(Folders.AssemblyFolder(asked.Tests), null));
        fitting = armed.Guide is not null;
        var count = new Count { Limit = SearchLimit(trial.Inputs) };
        try
        {
            SearchUntilOver(armed, trial, count);
        }
        catch (PropertyFailedException failure)
        {
            SearchFailed(armed, (folder, count), failure);
            throw;
        }
        Keep(armed, folder, found: false);
        armed.Searched(count);
    }

    /// <summary>
    /// The most tries a search runs: <c>PROPTASTIC_TRIES</c>, where it says, else no end but the
    /// budget's or a <c>STOP</c>; and for <c>.Exhaustively()</c>, no more than its entries and
    /// every value, as there's nothing more to run.
    /// </summary>
    private static int SearchLimit(Inputs inputs)
    {
        var said = Setting.Tries.Number() ?? int.MaxValue;
        return inputs.Every is { } every ? Math.Min(said, inputs.Entries + every.Count) : said;
    }

    /// <summary>Tries until the count or the search is over, saying its <c>PROGRESS</c> each <see cref="Armed.Every"/>.</summary>
    private void SearchUntilOver(Armed armed, Trial trial, Count count)
    {
        var said = Stopwatch.StartNew();
        while (count.Tried < count.Limit && !trial.Inputs.Done && !Over(armed, trial, count))
        {
            Searching(armed, count, trial);
            if (said.Elapsed >= Armed.Every)
            {
                armed.Progress(count);
                said.Restart();
            }
        }
    }

    /// <summary>
    /// Says what ended the search in <paramref name="failure"/>: <c>FOUND</c> where an input
    /// failed, the search's inputs kept in the folder, else what went wrong.
    /// </summary>
    private void SearchFailed(Armed armed, (string? Folder, Count Count) search, PropertyFailedException failure)
    {
        if (!reported)
        {
            armed.WentWrong(failure.Message);
            return;
        }
        // A search that finds inside its first second has said no PROGRESS, so it says how far it got.
        armed.Progress(search.Count);
        Keep(armed, search.Folder, found: true);
        armed.Found(foundId, search.Count);
    }

    /// <summary>Keeps what the guided search kept in <paramref name="folder"/>, for the next search to start from, at most <c>PROPTASTIC_FUZZ_KEEP</c>.</summary>
    private static void Keep(Armed armed, string? folder, bool found)
    {
        if (armed.Guide is { } guide && folder is not null)
        {
            FuzzKept.Write(folder, new SearchKept(guide.Kept, guide.FirstReached, found), Setting.FuzzKeep.Number() ?? KeptByDefault);
        }
    }

    /// <summary>One input of the search: the guide's, where it's guided, what it compared with and reached taken in.</summary>
    private void Searching(Armed armed, Count count, Trial trial)
    {
        Probes.Clear();
        Compares.Keep(armed.Guide is not null);
        try
        {
            Try(count, trial, armed.Guide?.Next());
        }
        finally
        {
            armed.Guide?.Compared(Compares.KeptNumbers, Compares.KeptTexts);
            Compares.Keep(false);
        }
        armed.Guide?.Took(lastDrawn, armed.Reached.Took(), lastFits);
    }

    /// <summary>
    /// What <paramref name="source"/>'s input did, watched for a hang where the process searches:
    /// only while it runs, so never between inputs or while a find is shrunk. A replay is named by
    /// the choices it replays, one drawn afresh by what it has drawn so far.
    /// </summary>
    private Failed? Watched(Source source)
    {
        if (watching is not { } watch)
        {
            return Tried(source);
        }
        watch.Started(() => source.Naming().Text);
        try
        {
            return Tried(source);
        }
        finally
        {
            watch.Ended();
        }
    }

    /// <summary>A new list of where a try's draws that can fit a value take their choices, where a guided search keeps them; else null.</summary>
    private List<Fit>? Fits() => fitting ? [] : null;

    /// <summary>Whether the search is over before its next try: told to stop, or its budget spent, once a try has run.</summary>
    private static bool Over(Armed armed, Trial trial, Count count) =>
        count.Tried > 0 && (armed.Stopping || (trial.Budget is { } most && trial.Clock.Elapsed >= most));
}
