using System;
using System.Diagnostics;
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
    /// <summary>Whether the run's failure was found and reported, not a run that gave up.</summary>
    private bool reported;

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
        armed.Started(asked.Tests);
        var count = new Count { Limit = Setting.Tries.Number() ?? int.MaxValue };
        var said = Stopwatch.StartNew();
        try
        {
            while (count.Tried < count.Limit && !Over(armed, trial, count))
            {
                Probes.Clear();
                try
                {
                    Try(count, trial);
                }
                finally
                {
                    armed.Reached.Took();
                }
                if (said.Elapsed >= Armed.Every)
                {
                    armed.Progress(count);
                    said.Restart();
                }
            }
        }
        catch (PropertyFailedException failure)
        {
            if (!reported)
            {
                armed.WentWrong(failure.Message);
                throw;
            }
            // A search that finds inside its first second has said no PROGRESS, so it says how far it got.
            armed.Progress(count);
            armed.Found(foundId, count);
            throw;
        }
        armed.Searched(count);
    }

    /// <summary>Whether the search is over before its next try: told to stop, or its budget spent, once a try has run.</summary>
    private static bool Over(Armed armed, Trial trial, Count count) =>
        count.Tried > 0 && (armed.Stopping || (trial.Budget is { } most && trial.Clock.Elapsed >= most));
}
