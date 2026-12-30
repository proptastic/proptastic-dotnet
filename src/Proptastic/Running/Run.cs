using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using Proptastic.Choices;
using Proptastic.Random;
using Proptastic.Report;
using Proptastic.Search;

namespace Proptastic.Running;

/// <summary>
/// One run of a property: its examples, then its random tries from a stream keyed on the test's
/// name, and on a failure, the shrink and the failure as every edition prints it.
/// </summary>
internal sealed partial class Run(Asked asked)
{
    /// <summary>The most a filter may reject for each try asked for before the run gives up.</summary>
    private const int DiscardsPerTry = 10;

    /// <summary>A width no counterexample reaches, so it's written on one line, as a corpus entry keeps it.</summary>
    private const int Unbroken = 1 << 20;

    /// <summary>The tz database the saved counterexample that failed again was saved under, if it says.</summary>
    private string? savedUnder;

    /// <summary>What a flaky failure warns, on its <c>!</c> lines, as every edition says it.</summary>
    internal const string FlakyWarning =
        "flaky: the same input passed and failed, so the result depends on more than the input:\n"
        + "time, shared state, threads or iteration order. A pinned example will be flaky too.";

    /// <summary>What <see cref="Properties.Classify"/> counted over the run's tries.</summary>
    private readonly Classified classified = new();

    /// <summary>The best-scoring tries so far, for <see cref="Properties.Target(double)"/>: set once the run knows its seed.</summary>
    private Targeting targeting = new(0);

    /// <summary>What the words inside the check said of the last try run.</summary>
    private Trying lastTry = new();

    /// <summary>What drawing the last try's values took, for the health checks.</summary>
    private DrawClock lastDrawing = DrawClock.Start().Stop();

    private Health health = new(new Dictionary<string, string>());

    private readonly Determinism determinism = new();

    /// <summary>Whether the run's budget ran out, after which nothing runs again.</summary>
    private bool ranOut;

    /// <summary>The tries each rejecter discarded, for a run that gives up to name the one that discarded the most.</summary>
    private readonly Discards discards = new();

    /// <summary>Where the run tells a failure with no counterexample (decision 218): none in a search, which claims no pass.</summary>
    private Telling? told;

    /// <summary>Runs the property, and throws a <see cref="PropertyFailedException"/> where it fails.</summary>
    internal void Check()
    {
        Setting.CheckAll();
        var token = Settings.Token();
        var armed = Armed.Taken(SearchedId);
        var keeping = Keeping.For(asked);
        if (armed is null && token is not null)
        {
            Replay(token, keeping);
            return;
        }
        Try(armed, keeping);
    }

    /// <summary>Runs the property's examples, its saved counterexample, its corpus and its random tries, or, where <paramref name="armed"/>, its search.</summary>
    private void Try(Armed? armed, Keeping? keeping)
    {
        // first, so a property that fails on an example or a saved counterexample is rekeyed too
        keeping?.Rekey(Decodes);
        var telling = new Telling(asked, keeping, classified);
        told = armed is null ? telling : null;
        Before(armed, () => ExamplesPass(telling));
        var (seed, seeded) = armed is { } searching ? (searching.Seed, "setting") : Seeded();
        var tries = Settings.Tries(asked.Tries);
        var budget = Settings.Budget();
        telling.Manifest(seed, seeded, tries, budget);
        Before(armed, () => SavedPasses(keeping, telling));
        var trial = new Trial(Prepared(keeping, seed, armed is not null), seed, (keeping, telling), (budget, Stopwatch.StartNew()));
        if (armed is not null)
        {
            Search(armed, trial);
            return;
        }
        Passes(trial, tries);
    }

    /// <summary>
    /// The run's inputs, the corpus <paramref name="keeping"/> holds, then a stream keyed on
    /// <paramref name="seed"/> and the test's name, its targeting and health checks started. A
    /// search, where <paramref name="searching"/>, searches the property as it would without
    /// <c>.InEveryState(…)</c> or <c>.Exhaustively()</c>, as every edition's does (decision 223).
    /// </summary>
    private Inputs Prepared(Keeping? keeping, Seed seed, bool searching)
    {
        var entries = Entries(keeping);
        Matrix(keeping, entries);
        var states = asked.Places is { } places && !searching ? new StateSearch(places) : null;
        var every = asked.Exhaustively && states is null && !searching ? Every() : null;
        var inputs = new Inputs(entries, new SplitMix64(Streams.StreamSeed(seed, asked.Test)), every, states);
        targeting = new Targeting(seed.Value);
        health = new Health(asked.Allowed);
        return inputs;
    }

    /// <summary>The run's random tries, <paramref name="tries"/> of them, or its every value, then all a pass judges and says.</summary>
    private void Passes(Trial trial, int tries)
    {
        var (inputs, seed) = (trial.Inputs, trial.Seed);
        var count = new Count { Limit = Limit(inputs, tries) };
        TryUpToLimit(count, trial);
        JudgedLater(trial, count);
        Judged(seed, count);
        var incomplete = Covered(count, tries, trial);
        determinism.AfterTries(AgainFor(seed));
        Followed(seed, count);
        PrintPassed(count, inputs);
        Log(count.Budget is null ? "passed" : "budget", count, "-", (trial.Keeping, inputs.Corpus));
        PrintStatistics(count);
        count.Targets = targeting.Started ? [.. targeting.Scores()] : null;
        trial.Telling.Passed(seed, count, incomplete);
    }

    /// <summary>
    /// Tries until the count reaches its limit, or the budget runs out first. A budget never stops a
    /// property before a try has run (decision 213): it's read only once a try has run and wasn't
    /// discarded, a corpus entry's among them, so a pass it cut short tried at least one. Tries
    /// all discarded go on past the budget until one runs or the run gives up, as without one. A
    /// search over every state keeps to a limit of its own, but for the runs that show why it stops;
    /// where one of its runs failed on a walk, that's still how a budget that ran out ends it.
    /// </summary>
    private void TryUpToLimit(Count count, Trial trial)
    {
        while ((trial.Inputs.States is not null || count.Tried < count.Limit) && !trial.Inputs.Done)
        {
            if (count.Tried > 0 && trial.Budget is { } most && trial.Clock.Elapsed >= most && trial.Inputs.States?.Breaks() != true)
            {
                RanOut(count, most, trial.Inputs.States);
                return;
            }
            Try(count, trial);
        }
    }

    /// <summary>Every value the draws can take, for <c>.Exhaustively()</c>; refused where there are too many.</summary>
    private List<Choice[]> Every() => Exhaustive.Every(asked.Draw, Exhaustive.Most) ?? throw new ArgumentException(Exhaustive.TooMany(asked.Shown));

    /// <summary>One try from the run's inputs, counted; it throws where the property fails.</summary>
    private void Try(Count count, Trial run, Choice[]? guided = null)
    {
        var inputs = run.Inputs;
        var drawn = Drawn(count, inputs, guided);
        if (inputs.By == By.Random)
        {
            Healthy(drawn.Source, run.Seed, count);
        }
        if (Visited(inputs, drawn, (run.Seed, count)) is not var (source, sizes, outcome, _))
        {
            return;
        }
        if (Discarded(source, count, run.Seed))
        {
            return;
        }
        Counted(count, inputs.FromEntry);
        Recorded(source, sizes);
        if (outcome is { } failed)
        {
            throw Failure(failed, count, run, source.Typed.Choices);
        }
        count.Random += inputs.By == By.Random ? 1 : 0;
        determinism.Passed(count.Tried, source.Typed.Choices);
        Kept(FoundOn(count, run), source.Typed.Choices);
    }

    /// <summary>Whether the try that drew from <paramref name="source"/> was discarded, so counted; it throws where the run gives up.</summary>
    private bool Discarded(Source source, Count count, Seed seed)
    {
        if (source.Rejected is not { } by)
        {
            return false;
        }
        count.Discarded++;
        discards.Add(by);
        GiveUpPast(count, seed);
        return true;
    }

    /// <summary>
    /// A try's source, from the run's inputs: guided, targeted once a quarter of the tries are
    /// done, or the next; the sizes it draws; and what came of its draw and run, null where it passed.
    /// </summary>
    private Visit Drawn(Count count, Inputs inputs, Choice[]? guided)
    {
        var targeted = targeting.Started && !inputs.EntryLeft && inputs.Every is null && inputs.States is null && count.Tried + 1 > count.Limit / 4;
        inputs.States?.Follow(classified.Counts.Count == 0);
        var source = inputs.Next(guided ?? (targeted ? targeting.Next() : null));
        List<SizeDrawn> sizes = [];
        source.Sizes = sizes;
        source.Fitting = lastFits = Fits();
        var outcome = Watched(source);
        lastDrawn = source.Drew.Choices;
        return new Visit(source, sizes, outcome, lastTry);
    }

    /// <summary>A try that ran, counted in the classifications and <paramref name="sizes"/>, its requirements and its targets.</summary>
    private void Recorded(Source source, List<SizeDrawn> sizes)
    {
        classified.Add(lastTry);
        classified.Sizes.Add(sizes);
        Require(lastTry);
        targeting.Scored(lastTry.Targets, source.Typed.Choices);
    }

    /// <summary>The try <paramref name="count"/> reached failed: logged, judged and shrunk, the exception that says so.</summary>
    private PropertyFailedException Failure(Failed failed, Count count, Trial run, Choice[] choices)
    {
        var inputs = run.Inputs;
        Log("failed", count, inputs.Said, (run.Keeping, inputs.Corpus));
        var found = FoundOn(count, run);
        JudgedLater(run, count, (found, choices));
        return Reporting(failed, found, (run.Keeping, run.Telling), (count.Tried, count.Discarded, inputs.FromEntry));
    }

    /// <summary>Where the try <paramref name="count"/> reached was found: by the run's seed, but for a corpus entry's or a search's, which tells no pass.</summary>
    private Found FoundOn(Count count, Trial run) =>
        new(count.Tried, run.Seed) { By = run.Inputs.FromEntry || told is null ? FoundBy.Kept : FoundBy.Seed };

    /// <summary>The run's seed, and where it came from: the chain's, <c>PROPTASTIC_SEED</c>, or drawn afresh.</summary>
    private (Seed Seed, string Seeded) Seeded() =>
        asked.Seed is { } chain ? (chain, "chain")
        : Settings.SeedSaid(seed => Rerun.Line(asked.Identity, seed, Hosts.Of(asked.Tests))) is { } said ? (said, "setting")
        : (new Seed((ulong)System.Random.Shared.NextInt64() ^ ((ulong)System.Random.Shared.Next() << 63)), "random");

    /// <summary>What drawing from <paramref name="source"/> and running the body came to: the failure, if it failed.</summary>
    private Failed? Tried(Source source)
    {
        var drawing = DrawClock.Start();
        var values = asked.Draw(source);
        lastDrawing = drawing.Stop();
        if (source.Refusal is { } refusal)
        {
            throw new ArgumentException(Dialect.Hinted(refusal));
        }
        Fitting(source);
        var thrown = source.Rejected is null ? Attempt(values) : null;
        if (thrown is Rejection rejection)
        {
            source.Reject(rejection.By);
        }
        if (thrown is null or Rejection)
        {
            return null;
        }
        return new Failed(source.Typed, values, Fault.Of(thrown, asked.Tests), thrown, source.DrewRegionZones ? TzDatabase.Version : null);
    }

    private Exception? Attempt(object?[] values)
    {
        lastTry = new Trying();
        var mark = Frameworks.Mark();
        try
        {
            lastTry.During(() => asked.Body(values));
            return null;
        }
        catch (Exception thrown) when (thrown is not PropertyFailedException)
        {
            Frameworks.ForgetSince(mark);
            return Assumptions.Of(thrown) is { } by ? new Rejection(by) : thrown;
        }
    }

    /// <summary><c>1 try</c>, <c>1,024 tries</c>.</summary>
    internal static string Counted(int count, string one, string many) =>
        count.ToString("N0", CultureInfo.InvariantCulture) + " " + (count == 1 ? one : many);
}
