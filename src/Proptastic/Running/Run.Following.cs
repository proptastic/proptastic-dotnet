using System.Collections.Generic;
using Proptastic.Json;
using Proptastic.Report;

namespace Proptastic.Running;

/// <summary>What a run follows, a model or a spec: its counts taken on each counted try, judged once the tries pass, and its claim told.</summary>
internal interface IFollowed
{
    /// <summary>Counts the try just run, which the run counted.</summary>
    void Counted();

    /// <summary>What the run fails with when the tries said less than a pass would claim, saying how to see it again; null when they didn't.</summary>
    Unmet? Floor(Seed seed, string? rerun);

    /// <summary>What a pass checked, and how sure it is from the <paramref name="random"/> tries it passed.</summary>
    string Claim(int random);

    /// <summary>What its claim's how sure counts: a model's tries, or a spec's runs.</summary>
    Unit Unit { get; }

    /// <summary>Writes what a pass's event says of what was followed into <paramref name="event"/>.</summary>
    void Said(JsonObject @event);

    /// <summary>Whether it judges the runs only once they ran, so a run must be kept to run again.</summary>
    bool JudgesLater => false;

    /// <summary>
    /// Judges the runs once they all ran, where their steps weren't judged as they were taken
    /// (decision 110): whether one took a step that fails; from then on, each run is judged as it
    /// runs. It throws a <see cref="Modelling.ModelFailure"/> where it can't judge them.
    /// </summary>
    bool FailedLater() => false;
}

/// <summary>
/// What a run that follows a model or a spec fails with when its tries said less than a pass would
/// claim: the outcome or action, <paramref name="Name"/>, that never came up, or came up though
/// <c>.Unreachable</c> said it can't, and the failure's <paramref name="Message"/>.
/// </summary>
internal sealed record Unmet(string Name, string Message);

/// <summary>A run that follows a model: once the tries pass, its outcomes judged, then its claim printed.</summary>
internal sealed partial class Run
{
    /// <summary>The tries run so far, each where it was found and its choices, kept where what the run follows judges them only once they ran.</summary>
    private readonly List<(Found Found, IReadOnlyList<Choices.Choice> Choices)> ran = [];

    /// <summary>A try that passed, kept to run again where what the run follows judges the runs only once they ran.</summary>
    private void Kept(Found found, IReadOnlyList<Choices.Choice> choices)
    {
        if (asked.Following is { JudgesLater: true })
        {
            ran.Add((found, choices));
        }
    }

    /// <summary>
    /// Once the tries ran, or one failed, <paramref name="failing"/>, whether what the run follows,
    /// judging the runs once they ran, finds one took a step that fails it (decision 110): if so,
    /// the examples, the saved counterexample and the tries run again, in order, judged as they
    /// run, and the first to fail fails the property; where none fails now, it's flaky.
    /// </summary>
    private void JudgedLater(Trial trial, Count count, (Found Found, IReadOnlyList<Choices.Choice> Choices)? failing = null)
    {
        if (!FailedLater())
        {
            return;
        }
        ExamplesPass(trial.Telling);
        SavedPasses(trial.Keeping, trial.Telling);
        foreach (var (found, choices) in failing is { } last ? [.. ran, last] : ran)
        {
            if (Tried(Source.Spanned(choices)) is { } again)
            {
                throw Reporting(again, found, (trial.Keeping, trial.Telling), (found.Try ?? 0, 0, false));
            }
        }
        var message = $"{asked.Shown}: a step its runs took failed once they all ran, but no run fails when run again: {FlakyWarning}";
        // the failing try, where one ended the tries, passed when it ran again but not before
        var passed = count.Tried - (failing is null ? 0 : 1);
        Inconclusive(new Ending(Ending.Flaky, [], message), trial.Seed, (passed, count.Discarded));
        throw new PropertyFailedException(message);
    }

    /// <summary>Whether what the run follows found a run took a step that fails it; a model that refused fails the property.</summary>
    private bool FailedLater()
    {
        try
        {
            return asked.Following?.FailedLater() == true;
        }
        catch (Modelling.ModelFailure refused)
        {
            throw new PropertyFailedException(refused.Message, refused);
        }
    }

    /// <summary>A try counted, a corpus entry's among them, and where the property follows a model, the outcome it reached.</summary>
    private void Counted(Count count, bool fromEntry)
    {
        count.Tried++;
        count.Entries += fromEntry ? 1 : 0;
        asked.Following?.Counted();
    }

    /// <summary>
    /// Where the property follows a model, fails when its outcomes say the pass would claim more
    /// than the tries showed (decision 77), else prints the claim and how sure it is, over the
    /// random tries it passed (decision 37).
    /// </summary>
    private void Followed(Seed seed, Count count)
    {
        if (asked.Following is not { } following)
        {
            return;
        }
        var rerun = RerunFacts(seed) is [{ } line] ? line.Value : null;
        if (following.Floor(seed, rerun) is { } unmet)
        {
            Inconclusive(new Ending(Ending.Outcomes, [unmet.Name], unmet.Message), seed, (count.Tried, count.Discarded));
            throw new PropertyFailedException(unmet.Message);
        }
        Printed.Out.WriteLine(Colour.Painted(following.Claim(count.Random)));
    }
}
