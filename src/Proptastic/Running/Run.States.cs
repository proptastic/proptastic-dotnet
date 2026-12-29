using System.Collections.Generic;

namespace Proptastic.Running;

/// <summary>A run that visits every state of a small stateful model in place of random tries: <c>.InEveryState(…)</c> (decision 223).</summary>
internal sealed partial class Run
{
    /// <summary>The first run of the search over every state to fail past the way it was sent to take, if one has.</summary>
    private Visit? brokeOnAWalk;

    /// <summary>A try as it went: its source, the sizes it drew, what came of it and what the words inside the check said.</summary>
    private sealed record Visit(Source Source, List<SizeDrawn> Sizes, Failed? Outcome, Trying Tried);

    /// <summary>
    /// Tells the search over every state, where there is one, how the run it asked for,
    /// <paramref name="ran"/>, went: the run, or null where it failed past what it was asked for,
    /// which the search leaves for a shorter run. A run that walked on counts as one for each way
    /// it took. Where the search stops short of every state, the property fails with no
    /// counterexample, its event inconclusive.
    /// </summary>
    private Visit? Visited(Inputs inputs, Visit ran, (Seed Seed, Count Count) run)
    {
        if (inputs.By != By.Every || inputs.States is not { } states)
        {
            return ran;
        }
        try
        {
            return Told(states, ran, run.Count);
        }
        catch (StateSearch.Stopped stopped)
        {
            var message = stopped.Rendered(asked.Shown, Settings.Width());
            Inconclusive(new Ending(Ending.States, [], message), run.Seed, (run.Count.Tried, run.Count.Discarded));
            throw new PropertyFailedException(message);
        }
    }

    private Visit? Told(StateSearch states, Visit ran, Count count)
    {
        // that run did fail, whether or not it does now: the one that breaks is one that broke on a walk
        var visit = states.Breaking ? brokeOnAWalk! : ran;
        lastTry = visit.Tried;
        if (visit.Outcome is null)
        {
            count.Tried += states.Went(visit.Source.Drew.Choices, visit.Source.Rejected is null);
            return visit;
        }
        var ways = states.Failed(visit.Source.Drew.Choices);
        count.Tried += ways;
        if (ways == 0)
        {
            return visit;
        }
        brokeOnAWalk ??= visit;
        return null;
    }
}
