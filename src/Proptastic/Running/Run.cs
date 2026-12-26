using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Proptastic.Choices;
using Proptastic.Explain;
using Proptastic.Files;
using Proptastic.Random;
using Proptastic.Report;
using Proptastic.Search;
using Proptastic.Stateful;

namespace Proptastic.Running;

/// <summary>What a property's check runs: how it draws its inputs and runs its body, and what it was asked.</summary>
internal sealed record Asked(
    string Test,
    Func<Source, object?[]> Draw,
    Action<object?[]> Body,
    IReadOnlyList<string?> Names,
    IReadOnlyList<Example> Examples,
    Seed? Seed,
    int? Tries,
    Assembly Tests,
    Identity? Identity = null,
    (string Path, int Line) At = default,
    string Shape = "",
    string? Key = null)
{
    /// <summary>Whether the property runs every value its draws can take, once each, in place of random tries: <c>.Exhaustively()</c>.</summary>
    internal bool Exhaustively { get; init; }

    /// <summary>The health checks said to be fine for the property, each with why: <c>.Allow(…)</c>.</summary>
    internal IReadOnlyDictionary<string, string> Allowed { get; init; } = new Dictionary<string, string>();

    /// <summary>The model the property follows, <c>.Follows(…)</c>: its claim printed and its outcomes judged on a pass.</summary>
    internal IFollowed? Following { get; init; }

    /// <summary>
    /// The test's name as a failure's header shows it: with the name its framework shows it by,
    /// where the code gives one, quoted after it, <c>Keeps_size ("sorting keeps every element")</c>
    /// (decision 180).
    /// </summary>
    internal string Shown => Identity?.DisplayName is { } display ? $"{Test} ({Escaping.Quoted(display)})" : Test;

    /// <summary>The key of the property's corpus: <c>id.</c> and its <c>.Id(…)</c>, else its test's id.</summary>
    internal string? CorpusKey => Key is { } id ? "id." + id : Identity?.Id;
}

/// <summary>What the explain phase said: the draws that didn't matter, and each draw with its parts that didn't left out, null for one with none.</summary>
internal sealed record Explained(IReadOnlyList<int> Free, IReadOnlyList<Spelled?> Elided)
{
    internal static readonly Explained Nothing = new([], []);
}

/// <summary>
/// A try that failed: its choices, the values drawn from them and its fault, and the tz database's
/// version where it drew a value in a region zone (decision 91).
/// </summary>
internal sealed record Failed(Typed Drawn, object?[] Values, Fault Fault, Exception Thrown, string? Tzdb = null);

/// <summary>
/// What became of a failure before it's reported: the failure to report, the steps shrinking
/// took to it, and whether it was flaky, passing when it ran again, and so wasn't shrunk.
/// </summary>
internal sealed record Shrinking(Failed Failed, int Steps, bool Flaky)
{
    /// <summary>Whether the shrinker ran on it: not where it was flaky, nor with shrinking off.</summary>
    internal bool Shrank { get; init; } = !Flaky;
}

/// <summary>What a run's tries are drawn from and told to, and its budget, with the clock it's spent on.</summary>
internal sealed record Trial(Inputs Inputs, Seed Seed, (Keeping? Keeping, Telling Telling) Files, (TimeSpan? Budget, Stopwatch Clock) Spending)
{
    internal Keeping? Keeping => Files.Keeping;

    internal Telling Telling => Files.Telling;

    internal TimeSpan? Budget => Spending.Budget;

    internal Stopwatch Clock => Spending.Clock;
}

/// <summary>Where a failure was found: on a random try, counted from 1, or, with none, on the counterexample the last run saved.</summary>
internal sealed record Found(int? Try, Seed Seed)
{
    /// <summary>What an agent reads first: <c>a property failed after 3 tries · seed 0x5eed</c>.</summary>
    internal string Verdict =>
        $"a property failed {(Try is { } tried ? "after " + Run.Counted(tried, "try", "tries") : "on its saved counterexample")} · seed {Seed}";

    /// <summary>What the header says of it, flaky or not (decisions 18 and 118).</summary>
    internal string How(bool flaky) => (Try, flaky) switch
    {
        (null, false) => "failed on its saved counterexample",
        (null, true) => "failed on its saved counterexample, then passed when it ran again",
        (var tried, false) => $"failed after {Run.Counted(tried.Value, "try", "tries")}",
        (var tried, true) => $"failed on try {tried.Value.ToString("N0", CultureInfo.InvariantCulture)}, then passed when that input ran again",
    };
}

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

    /// <summary>
    /// The failure <paramref name="message"/> reports, its cause <paramref name="thrown"/>; but a
    /// check that returned false caused it alone, as the message says, so it has no cause to show.
    /// </summary>
    private static PropertyFailedException Failed(string message, Exception thrown) =>
        thrown is ReturnedFalse ? new(message) : new(message, thrown);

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
        var armed = Armed.Taken(SearchedId);
        var keeping = Keeping.For(asked);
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
        var trial = new Trial(Prepared(keeping, seed), seed, (keeping, telling), (budget, Stopwatch.StartNew()));
        if (armed is not null)
        {
            Search(armed, trial);
            return;
        }
        Passes(trial, tries);
    }

    /// <summary>The run's inputs, the corpus <paramref name="keeping"/> holds, then a stream keyed on <paramref name="seed"/> and the test's name, its targeting and health checks started.</summary>
    private Inputs Prepared(Keeping? keeping, Seed seed)
    {
        var entries = Entries(keeping);
        Matrix(keeping, entries);
        var inputs = new Inputs(entries, new SplitMix64(Streams.StreamSeed(seed, asked.Test)), asked.Exhaustively ? Every() : null);
        targeting = new Targeting(seed.Value);
        health = new Health(asked.Allowed);
        return inputs;
    }

    /// <summary>The run's random tries, <paramref name="tries"/> of them, or its every value, then all a pass judges and says.</summary>
    private void Passes(Trial trial, int tries)
    {
        var (inputs, seed) = (trial.Inputs, trial.Seed);
        var count = new Count { Limit = inputs.Every is { } every ? inputs.Entries + every.Count : Limit(tries, inputs.Entries) };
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
    /// all discarded go on past the budget until one runs or the run gives up, as without one.
    /// </summary>
    private void TryUpToLimit(Count count, Trial trial)
    {
        while (count.Tried < count.Limit)
        {
            if (count.Tried > 0 && trial.Budget is { } most && trial.Clock.Elapsed >= most)
            {
                RanOut(count, most);
                return;
            }
            Try(count, trial);
        }
    }

    /// <summary>Every value the draws can take, for <c>.Exhaustively()</c>; refused where there are too many.</summary>
    private List<Choice[]> Every() => Exhaustive.Every(asked.Draw, Exhaustive.Most) ?? throw new ArgumentException(Exhaustive.TooMany(asked.Shown));

    /// <summary>
    /// What a pass says before its statistics: that it ran every value, or, for a random pass over
    /// draws with no more ways to go than it tried, how to check them all (decision 47); nothing
    /// when its budget ran out first, as it then tried fewer than it meant to.
    /// </summary>
    private void PrintPassed(Count count, Inputs inputs)
    {
        if (count.Budget is not null)
        {
            return;
        }
        if (inputs.Every is not null)
        {
            Printed.Out.WriteLine(Colour.Painted(Exhaustive.Passed(asked.Shown, count.Tried, count.Discarded)));
        }
        else if (count.Tried > 0 && Exhaustive.Every(asked.Draw, count.Tried) is { } every)
        {
            Printed.Out.WriteLine(Colour.Painted(Exhaustive.Hint(asked.Shown, count.Tried, every.Count)));
        }
    }

    /// <summary>A pass's <c>Classify</c> and <c>sizes</c> tables, when <c>PROPTASTIC_STATISTICS</c> asks and there is either.</summary>
    private void PrintStatistics(Count count)
    {
        if ((classified.Counts.Count == 0 && classified.Sizes.IsEmpty) || !Setting.Statistics.On())
        {
            return;
        }
        Printed.Out.WriteLine(Statistics.Passed(asked.Shown, count.Tried, count.Discarded));
        if (classified.Counts.Count > 0)
        {
            Printed.Out.WriteLine(Statistics.Table(classified.Counts, Math.Max(1, count.Tried)));
        }
        if (!classified.Sizes.IsEmpty)
        {
            Printed.Out.WriteLine(Statistics.Sizes(classified.Sizes.Rows(asked.Names)));
        }
    }

    /// <summary>The <c>sizes</c> table under a <c>Classify</c> one, a blank line before it; nothing where no sized value was drawn.</summary>
    private string SizesTable() =>
        classified.Sizes.IsEmpty ? "" : "\n\n" + Statistics.Sizes(classified.Sizes.Rows(asked.Names));

    /// <summary>
    /// How many tries a run of <paramref name="tries"/> makes over a corpus of
    /// <paramref name="entries"/>: in the <c>pr</c> profile every entry, then the tries; else the
    /// entries are among the tries, and with none asked for, every entry runs (decision 208).
    /// </summary>
    private static int Limit(int tries, int entries) =>
        !Settings.EntriesCounted() ? entries + tries
        : tries > 0 ? tries
        : entries;

    /// <summary>The budget ran out before the tries did: the run is judged on the tries it made, and says so (decision 131).</summary>
    private void RanOut(Count count, TimeSpan budget)
    {
        count.Budget = Durations.Said(budget);
        ranOut = true;
        var passed = count.Tried.ToString("N0", CultureInfo.InvariantCulture);
        Printed.Error.WriteLine($"proptastic: {asked.Shown} passed {passed} of {Counted(count.Limit, "try", "tries")} before its budget of {count.Budget} ran out");
    }

    /// <summary>One try from the run's inputs, counted; it throws where the property fails.</summary>
    private void Try(Count count, Trial run, Choice[]? guided = null)
    {
        var inputs = run.Inputs;
        var (source, sizes, outcome) = Drawn(count, inputs, guided);
        if (inputs.By == By.Random)
        {
            Healthy(source, run.Seed, count);
        }
        if (source.Rejected is not null)
        {
            count.Discarded++;
            discards.Add(source.Rejected);
            GiveUpPast(count, run.Seed);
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
        Kept(new Found(count.Tried, run.Seed), source.Typed.Choices);
    }

    /// <summary>
    /// A try's source, from the run's inputs: guided, targeted once a quarter of the tries are
    /// done, or the next; the sizes it draws; and what came of its draw and run, null where it passed.
    /// </summary>
    private (Source Source, List<SizeDrawn> Sizes, Failed? Outcome) Drawn(Count count, Inputs inputs, Choice[]? guided)
    {
        var targeted = targeting.Started && !inputs.EntryLeft && inputs.Every is null && count.Tried + 1 > count.Limit / 4;
        var source = inputs.Next(guided ?? (targeted ? targeting.Next() : null));
        List<SizeDrawn> sizes = [];
        source.Sizes = sizes;
        source.Fitting = lastFits = Fits();
        var outcome = Watched(source);
        lastDrawn = source.Drew.Choices;
        return (source, sizes, outcome);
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
        var found = new Found(count.Tried, run.Seed);
        JudgedLater(run, count, (found, choices));
        return Reporting(failed, found, (run.Keeping, run.Telling), (count.Tried, count.Discarded, inputs.FromEntry));
    }

    /// <summary>How this property's choices run again, for <c>nondeterministic</c>, and what it says when they give another outcome (decision 160).</summary>
    private Again AgainFor(Seed seed) =>
        new(
            asked.Shown,
            !asked.Allowed.ContainsKey(Determinism.Check) && !ranOut,
            choices => Tried(Source.Spanned(choices))?.Thrown,
            (first, second) => Fault.Of(first, asked.Tests).Same(Fault.Of(second, asked.Tests)),
            (seed, RerunFacts(seed)));

    /// <summary>
    /// A random draw counted for the health checks, judged once their window is full, or the tries
    /// are done: the run fails on any it fails, as the same seed draws the same again, and a slow
    /// one only warns (decision 46).
    /// </summary>
    private void Healthy(Source source, Seed seed, Count count)
    {
        health.Count(source.Typed.Choices.Length, source.Rejected is not null, lastDrawing);
        if (health.Full)
        {
            Judged(seed, count);
        }
    }

    /// <summary>The health checks judged, once: a window not yet full is judged at the end of the tries, if it has 20 draws.</summary>
    private void Judged(Seed seed, Count count)
    {
        var failed = health.Judge();
        var rerun = RerunFacts(seed);
        if (health.Slowly(asked.Shown, seed, rerun) is { } slowly)
        {
            Printed.Error.WriteLine(slowly);
        }
        if (failed.Count > 0)
        {
            var message = Health.Failure($"{asked.Shown} failed a health check (seed {seed})", failed, rerun);
            Inconclusive(new Ending(Ending.HealthCheck, [.. failed.Select(check => check.Key)], message), seed, (count.Tried, count.Discarded));
            throw new InvalidOperationException(message);
        }
    }

    /// <summary>
    /// Tells the event of a run that failed though no input broke its check,
    /// <paramref name="ending"/>, after <paramref name="count"/>'s tries (decision 218): none in a
    /// search, which claims no pass.
    /// </summary>
    private void Inconclusive(Ending ending, Seed seed, (int Tries, int Discarded) count) =>
        told?.Inconclusive(ending, seed, count, RerunFacts(seed) is [{ } line] ? line.Value : null);

    /// <summary>The rerun line for <paramref name="seed"/>, as a fact, where the chain set no seed of its own.</summary>
    private List<Fact> RerunFacts(Seed seed) =>
        asked.Seed is null && Rerun.Line(asked.Identity, seed, Hosts.Of(asked.Tests)) is { } line ? [new Fact("rerun", line)] : [];

    /// <summary>Whether <paramref name="entry"/> draws as it was found: each of its choices in order, under the bound it was found with, none left over, and no filter rejecting it.</summary>
    private bool Decodes(Entry entry)
    {
        var source = Source.Replay(entry.Choices.Choices);
        try
        {
            asked.Draw(source);
        }
        catch (Exception undrawn) when (undrawn is not OutOfMemoryException)
        {
            return false;
        }
        return source.Rejected is null && source.Typed.Choices.SequenceEqual(entry.Choices.Choices);
    }

    /// <summary>The run's seed, and where it came from: the chain's, <c>PROPTASTIC_SEED</c>, or drawn afresh.</summary>
    private (Seed Seed, string Seeded) Seeded() =>
        asked.Seed is { } chain ? (chain, "chain")
        : Settings.SeedSaid(seed => Rerun.Line(asked.Identity, seed, Hosts.Of(asked.Tests))) is { } said ? (said, "setting")
        : (new Seed((ulong)System.Random.Shared.NextInt64() ^ ((ulong)System.Random.Shared.Next() << 63)), "random");

    private static IReadOnlyList<Entry> Entries(Keeping? keeping) => keeping?.Entries() ?? [];

    /// <summary>The counterexample the last run saved, first: it fails the property again, or it goes.</summary>
    private void SavedPasses(Keeping? keeping, Telling telling)
    {
        if (keeping?.Saved() is not { } saved)
        {
            return;
        }
        if (Tried(Source.Spanned(saved.Choices.Choices)) is { } failed)
        {
            savedUnder = saved.Tzdb;
            throw Reporting(failed, new Found(null, saved.Seed), (keeping, telling), (0, 0, false));
        }
        keeping.Passed();
    }

    /// <summary>
    /// A failure, replayed once and shrunk, or flaky and not, saved to replay first next time,
    /// reported, its header saying how and from which seed it was <paramref name="found"/>, and
    /// told in its event.
    /// </summary>
    private PropertyFailedException Reporting(
        Failed failed, Found found, (Keeping? Keeping, Telling Telling) files, (int Tries, int Discarded, bool FromCorpus) count)
    {
        var shrinking = Shrunk(failed, AgainFor(found.Seed));
        var shrunk = shrinking.Failed;
        var choices = new ChoiceSequence(shrunk.Drawn.Choices);
        var id = files.Keeping?.Save(found.Seed, choices, shrunk.Tzdb) ?? Counterexamples.Id(asked.Identity?.Id ?? asked.Test, choices.Text);
        files.Keeping?.Record(choices, () => Counterexample(shrunk.Values, width: Unbroken));
        var smaller = !shrunk.Drawn.Choices.SequenceEqual(failed.Drawn.Choices);
        var explained = smaller && shrunk.Thrown is not Traced ? WhatMattered(shrunk, found.Seed) : Explained.Nothing;
        var (thrown, said) = Reported(shrinking, found, explained);
        files.Telling.Failed(new Finding(shrunk, id, found.Seed, count, (smaller, shrinking.Steps, shrinking.Flaky), said));
        (reported, foundId) = (true, files.Keeping is null ? null : id);
        return thrown;
    }

    private void ExamplesPass(Telling telling)
    {
        for (var place = 0; place < asked.Examples.Count; place++)
        {
            var example = asked.Examples[place];
            var thrown = Attempt(example.Values);
            if (thrown is null)
            {
                // an example is among the tries a model's outcomes are counted over
                asked.Following?.Counted();
            }
            else if (thrown is not Rejection)
            {
                var via = example.Via is { } text ? $" (via {Escaping.Quoted(text)})" : "";
                var header = $"{asked.Shown} failed on example {place + 1} of {asked.Examples.Count}{via}";
                var traced = thrown as Traced;
                var counterexample = traced?.Trace.Text() ?? Counterexample(example.Values);
                var rendered = Block.Of(header, [new(traced is null ? "counterexample" : "steps", counterexample)], [], Settings.Width());
                telling.ExampleFailed(place + 1, (example.Values, thrown), new Said(rendered, counterexample, [], null, null));
                throw Failed(Agent.Shown(Led(rendered, thrown), "a pinned example failed"), thrown);
            }
        }
    }

    /// <summary>
    /// Gives up once more tries were rejected than 10 for each of <paramref name="count"/>'s limit,
    /// naming what rejected the most: a filter, <c>Assume</c> or a test framework's assumption.
    /// </summary>
    private void GiveUpPast(Count count, Seed seed)
    {
        var discarded = count.Discarded;
        if (discarded > count.Limit * DiscardsPerTry && discards.Most is ({ } by, var most))
        {
            var message = GaveUp(by, most, (count.Tried, discarded));
            Inconclusive(new Ending(Ending.GaveUp, [by], message), seed, (count.Tried, discarded));
            throw new PropertyFailedException(message);
        }
    }

    /// <summary>
    /// What a run that gave up says, as every edition says it: what rejected the most,
    /// <paramref name="by"/>, its share and count, <paramref name="most"/>, how few were checked,
    /// and how to build values that meet it, in the run's dialect.
    /// </summary>
    private string GaveUp(string by, int most, (int Checked, int Discarded) count)
    {
        var total = count.Checked + count.Discarded;
        var percent = (int)Math.Round(100.0 * most / total, MidpointRounding.AwayFromZero);
        var was = count.Checked == 1 ? "was" : "were";
        var example = Dialect.Current?.Combining ?? "ForAll(Domain(Integers(), Integers(), (a, b) => (Math.Min(a, b), Math.Max(a, b))))";
        return $"proptastic: {asked.Shown} gave up after {Counted(total, "try", "tries")}: {by} rejected {percent}% of them ({Grouped(most)}), "
            + $"so only {Grouped(count.Checked)} {was} checked.\n"
            + "Build values that meet it, in place of discarding the rest: combine domains so every value qualifies, as in\n"
            + "  " + example.Replace("\n", "\n  ", StringComparison.Ordinal);
    }

    /// <summary><c>1,024</c>: a count with its thousands grouped, as every edition groups them.</summary>
    private static string Grouped(int count) => count.ToString("N0", CultureInfo.InvariantCulture);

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

    /// <summary>
    /// <paramref name="found"/> replayed once, then the smallest failure the shrinker finds from
    /// it that fails the same way, and the smaller inputs it found on its way. One that passes
    /// when it runs again is flaky and isn't shrunk, as shrinking would chase noise (decision 18);
    /// with <c>PROPTASTIC_SHRINK=false</c>, none is.
    /// </summary>
    private Shrinking Shrunk(Failed found, Again rerunning)
    {
        if (Tried(Source.Spanned(found.Drawn.Choices)) is not { } again)
        {
            return new Shrinking(found, 0, Flaky: true);
        }
        if (!Settings.Shrinks())
        {
            return new Shrinking(found, 0, Flaky: false) { Shrank = false };
        }
        Ran RanOn(Source source)
        {
            var tried = Tried(source);
            determinism.Candidate(source.Typed.Choices, tried?.Thrown, rerunning);
            return tried is not null && tried.Fault.Same(found.Fault) ? Ran.Failing(tried.Drawn) : Ran.Passing(source.Drew);
        }
        var result = Shrinker.ShrinkRelated(again.Drawn, candidate => RanOn(Source.Spanned(candidate)), branched: tree => RanOn(Source.Branched(tree)));
        ShrinkRuns.Took(result.Runs);
        var smallest = Tried(Source.Spanned(result.Choices.Choices));
        return new Shrinking(smallest is not null && smallest.Fault.Same(found.Fault) ? smallest : found, result.Steps, Flaky: false);
    }

    /// <summary><paramref name="rendered"/> led by the statement of the test's own source <paramref name="thrown"/> was thrown at, where it can be read (decision 191).</summary>
    private string Led(string rendered, Exception thrown) =>
        thrown is Traced traced ? traced.Lead + "\n\n" + rendered
        : thrown is Modelling.Unfollowed ? thrown.Message + "\n\n" + rendered
        : SourceLine.Of(thrown, asked.Identity?.Type, Settings.Width()) is { } line ? line + "\n\n" + rendered : rendered;

    private (PropertyFailedException Thrown, Said Said) Reported(Shrinking shrinking, Found found, Explained explained)
    {
        var failed = shrinking.Failed;
        var header = $"{asked.Shown} {found.How(shrinking.Flaky)} (seed {found.Seed})";
        var shown = FirstFact(shrinking, explained);
        var counterexample = shown.Value;
        var facts = new List<Fact> { shown };
        var free = explained.Free.Select(place => Draws.Named([place], asked.Names)).ToList();
        if (explained.Free.Count > 0)
        {
            facts.Add(new Fact("fails for any", Draws.Named(explained.Free, asked.Names)));
        }
        if (failed.Tzdb is not null)
        {
            facts.Add(new Fact("tzdb", failed.Tzdb));
        }
        var pin = PinFact(failed);
        facts.Add(pin ?? SeedPin(found.Seed));
        var rerun = asked.Seed is null ? Rerun.Line(asked.Identity, found.Seed, Hosts.Of(asked.Tests)) : null;
        if (rerun is not null)
        {
            facts.Add(new Fact("rerun", rerun));
        }
        var rendered = Block.Of(header, facts, Warnings(shrinking.Flaky, explained), Settings.Width()) + StatisticsOf(found);
        return (Failed(Agent.Shown(Led(rendered, failed.Thrown), found.Verdict), failed.Thrown), new Said(rendered, counterexample, free, pin?.Value, rerun));
    }

    /// <summary>The failure's first fact: a stateful test's shrunk steps, else its counterexample, shrunk or not.</summary>
    private Fact FirstFact(Shrinking shrinking, Explained explained)
    {
        var failed = shrinking.Failed;
        if (failed.Thrown is Traced traced)
        {
            return new Fact("shrunk steps", traced.Trace.Text());
        }
        return new Fact(shrinking.Shrank ? "shrunk counterexample" : "counterexample", Counterexample(failed.Values, explained.Elided));
    }

    /// <summary>
    /// The pin of an input with no source form, the seed that found it, as every edition writes
    /// it: <c>.Seed(0x5eed)  // no source form for this input</c>. An event's pin stays null.
    /// </summary>
    private static Fact SeedPin(Seed seed) =>
        new("pin it", Dialect.Current?.SeedPin(seed) ?? $".Seed({seed})  // no source form for this input");

    /// <summary>The <c>pin it</c> fact for <paramref name="failed"/>: its values, or a stateful test's steps, with the note they carry; null without a source form.</summary>
    private Fact? PinFact(Failed failed)
    {
        if (failed.Thrown is not Traced traced)
        {
            return Pin(failed.Values, failed.Drawn.Choices) is { } pin ? new Fact("pin it", pin) : null;
        }
        return traced.Trace.Pin(Settings.Width()) is { } steps ? new Fact("pin it", steps, traced.Trace.Note) : null;
    }

    /// <summary>What <see cref="Properties.Classify"/> counted, under a failure <paramref name="found"/> on a try, a blank line before it; nothing where it counted nothing.</summary>
    private string StatisticsOf(Found found) =>
        classified.Counts.Count == 0 ? "" : "\n\n" + Statistics.Table(classified.Counts, Math.Max(1, found.Try ?? 0)) + SizesTable();

    /// <summary>
    /// The <c>!</c> lines a failure ends with, in every edition's order: a flaky input, a saved
    /// counterexample replayed under another tz database than it was saved under, then the first
    /// draw it names that has no name (decision 189).
    /// </summary>
    private List<string> Warnings(bool flaky, Explained explained)
    {
        var warnings = new List<string>();
        if (flaky)
        {
            warnings.Add(FlakyWarning);
        }
        if (TzDatabase.OtherThan(savedUnder) is { } otherTzdb)
        {
            warnings.Add(otherTzdb);
        }
        if (Draws.Unnamed(explained.Free, asked.Names) is { } draw)
        {
            warnings.Add($"{draw} has no name: name it in the check's parameters, or name its domain with .Named(\"…\")");
        }
        return warnings;
    }

    private string Counterexample(object?[] values, IReadOnlyList<Spelled?>? elided = null, int? width = null)
    {
        var draws = values.Select((value, place) => (Spelled?)elided?.ElementAtOrDefault(place) ?? Shown.Of(value))
            .Select((shown, place) => asked.Names[place] is { } name ? new Field(name + " = ", shown) : shown);
        return Block.Counterexample([.. draws], width ?? Settings.Width());
    }

    /// <summary>
    /// What the explain phase says of the shrunk failure <paramref name="shrunk"/>: the draws that
    /// didn't matter (decisions 60 and 197), and each other draw with the parts that didn't matter
    /// left out (decision 192).
    /// </summary>
    private Explained WhatMattered(Failed shrunk, Seed seed)
    {
        var redrawing = new Redrawing(source => CameOut(source, shrunk.Fault), shrunk.Drawn.Choices, seed.Value, Settings.Redraws())
        {
            Drawn = DrawnOnly,
        };
        var free = Draws.Free(redrawing, shrunk.Drawn.Spans);
        var drawn = Forms(shrunk.Drawn.Choices);
        return new Explained(free, Relations.General(redrawing, asked.Draw, asked.Names, (free, Parts.Elided(redrawing, (drawn, shrunk.Drawn.Spans), free))));
    }

    /// <summary>How a try on <paramref name="source"/> came out against the shrunk input's <paramref name="fault"/>.</summary>
    private Outcome CameOut(Source source, Fault fault)
    {
        var values = asked.Draw(source);
        if (source.Rejected is not null)
        {
            return Outcome.Rejected;
        }
        var thrown = Attempt(values);
        if (thrown is Rejection)
        {
            return Outcome.Rejected;
        }
        if (thrown is null || !Fault.Of(thrown, asked.Tests).Same(fault))
        {
            return Outcome.Passed;
        }
        return new Outcome(Came.Failed, Forms(source.Choices.Choices));
    }

    /// <summary>Each draw <paramref name="source"/> makes, as a failure prints it, the check not run; null where a filter rejected them.</summary>
    private List<Spelled>? DrawnOnly(Source source)
    {
        var values = asked.Draw(source);
        return source.Rejected is null ? [.. values.Select(Shown.Of)] : null;
    }

    /// <summary>Each draw as a failure prints it, drawn again from <paramref name="choices"/>, as the check may change what it's handed.</summary>
    private List<Spelled> Forms(IReadOnlyList<Choice> choices) => [.. asked.Draw(Source.Replay(choices)).Select(Shown.Of)];

    /// <summary>
    /// The line that runs this input first, written in C# or the run's dialect, each value named where there are more
    /// than one; each value a <c>WrittenAs(…)</c> said the form of, as drawn again from <paramref name="choices"/>, in that form.
    /// </summary>
    private string? Pin(object?[] values, IReadOnlyList<Choice> choices)
    {
        var noting = Source.Noting(choices);
        asked.Draw(noting);
        var written = Shown.Written(values, noting.Notes);
        if (written.Any(value => value is null))
        {
            return null;
        }
        if (Dialect.Current is { } dialect)
        {
            return dialect.Pin([.. written.Select(value => value!)], asked.Names).Rendered(0, 0, Settings.Width());
        }
        var named = written.Select((value, place) =>
            asked.Names[place] is { } name && values.Length > 1 ? new Field($"/* {name} */ ", value!) : value!);
        return new Items(".Example(", [.. named], ")").Rendered(0, 0, Settings.Width());
    }

    /// <summary><c>1 try</c>, <c>1,024 tries</c>.</summary>
    internal static string Counted(int count, string one, string many) =>
        count.ToString("N0", CultureInfo.InvariantCulture) + " " + (count == 1 ? one : many);
}
