namespace Proptastic.Running;

/// <summary>A run that visits every state of a small stateful model in place of random tries: <c>.InEveryState(…)</c> (decision 223).</summary>
internal sealed partial class Run
{
    /// <summary>
    /// Tells the search over every state how the run it asked for went, unless it failed, as then
    /// that's how the property ends. Where the search stops short of every state, the property
    /// fails with no counterexample, its event inconclusive.
    /// </summary>
    private void Visited(Inputs inputs, Source source, Failed? outcome, (Seed Seed, Count Count) run)
    {
        if (inputs.By != By.Every || inputs.States is not { } states || outcome is not null)
        {
            return;
        }
        try
        {
            states.Went(source.Drew.Choices, source.Rejected is null);
        }
        catch (StateSearch.Stopped stopped)
        {
            var message = stopped.Rendered(asked.Shown, Settings.Width());
            Inconclusive(new Ending(Ending.States, [], message), run.Seed, (run.Count.Tried, run.Count.Discarded));
            throw new PropertyFailedException(message);
        }
    }
}
