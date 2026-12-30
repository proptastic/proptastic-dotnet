using System;
using Proptastic.Files;
using Proptastic.Report;

namespace Proptastic.Running;

/// <summary>
/// A run given a replay token (decision 226): the one input it holds and nothing else, no pinned
/// example, saved counterexample, corpus entry or random try. It fails the property as any
/// counterexample does, but isn't shrunk; or the property passes on it, claiming nothing of what a
/// run's tries reach.
/// </summary>
internal sealed partial class Run
{
    /// <summary>The token whose input is being run, which each try's choices must be; null in any other run.</summary>
    private Token? replaying;

    /// <summary>Runs <paramref name="token"/>'s input alone, and says how it went; run again where what the property follows, judging the runs once they ran, found one took a step that fails it.</summary>
    private void Replay(Token token, Keeping? keeping)
    {
        var telling = new Telling(asked, keeping, classified);
        var (seed, seeded) = Seeded();
        telling.Manifest(seed, seeded, Settings.Tries(asked.Tries), Settings.Budget());
        (replaying, savedUnder) = (token, token.Tzdb);
        var (failed, discarded) = Replayed(token);
        if (FailedLater())
        {
            (failed, discarded) = Replayed(token);
        }
        if (failed is not null)
        {
            throw Reporting(failed, new Found(null, seed) { By = FoundBy.Token }, (keeping?.WithoutCorpus(), telling), (0, 0, false));
        }
        SayReplayed(token, discarded);
        telling.Replayed(seed, token, discarded is not null);
    }

    /// <summary>What <paramref name="token"/>'s input did: its failure, or what discarded it; refused where its choices weren't what the property drew, whatever the check made of them.</summary>
    private (Failed? Failed, string? Discarded) Replayed(Token token)
    {
        var source = Source.Spanned(token.Choices);
        var failed = Tried(source);
        return token.Fits(SearchedId, source.Choices.Choices) ? (failed, source.Rejected) : throw Misfit(token);
    }

    /// <summary>
    /// Refuses what the draws took from <paramref name="source"/>, before the check runs, where it
    /// isn't the token's: all of it, but for steps drawn as they're taken, which have drawn none yet.
    /// </summary>
    private void Fitting(Source source)
    {
        if (replaying is not { } token || source.Rejected is not null || (!asked.HintsExhaustively && source.Mark == 0))
        {
            return;
        }
        if (!token.Is(SearchedId, source.Choices.Choices))
        {
            throw Misfit(token);
        }
    }

    private ArgumentException Misfit(Token token) =>
        new($"proptastic: the replay token {token.Shown} doesn't fit {asked.Shown}: it's from another test, or this one's domains have changed since");

    /// <summary>Prints that the replayed input passed, or was <paramref name="discarded"/> and by what; and that another tz database may have drawn another.</summary>
    private void SayReplayed(Token token, string? discarded)
    {
        var said = discarded is null ? $"{asked.Shown} passed on the replayed input" : $"{asked.Shown} discarded the replayed input: {discarded}";
        var warnings = TzDatabase.OtherThanToken(token.Tzdb) is { } other ? new[] { other } : [];
        Printed.Out.WriteLine(Colour.Painted(Block.Of(said, [], warnings, Settings.Width())));
    }
}
