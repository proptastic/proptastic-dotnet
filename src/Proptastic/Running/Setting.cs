using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Proptastic.Running;

/// <summary>
/// One setting the contract's <c>settings</c> lists: its variable, what it takes and what it's
/// for, as a refusal says them, and which values it takes. A setting is read through its row here,
/// never by its variable's name elsewhere, so every one is checked as a property starts.
/// </summary>
internal sealed record Setting(string Variable, string Takes, string Concept, Func<string, bool>? Accepts = null)
{
    internal static readonly Setting Seed = new("PROPTASTIC_SEED", "0x and up to 16 hex digits", "the seed every random try is drawn from");
    internal static readonly Setting Tries = new("PROPTASTIC_TRIES", "a whole number", "how many tries each property makes", Whole);
    internal static readonly Setting Shrink = new("PROPTASTIC_SHRINK", "false to turn it off", "whether a failure is shrunk");
    internal static readonly Setting Redraws = new(
        "PROPTASTIC_REDRAWS", "a whole number", "how many times each value is drawn afresh, or 0 for none", Whole);
    internal static readonly Setting Profile = new("PROPTASTIC_PROFILE", "local, pr or nightly", "how much a run spends", OneOf("local", "pr", "nightly"));
    internal static readonly Setting Budget = new(
        "PROPTASTIC_BUDGET", "a duration: 500ms, 2s, 1m, 1h or PT2S", "the most time a property may spend trying", said => Durations.Read(said) is not null);
    internal static readonly Setting Certainty = new(
        "PROPTASTIC_CERTAINTY", "a chance above 0 and at most 0.05", "how often a Require call may be wrong, such as 1e-9", Chance);
    internal static readonly Setting Incomplete = new(
        "PROPTASTIC_INCOMPLETE", "report or fail", "what a property does with a share Require can't tell", OneOf("report", "fail"));
    internal static readonly Setting Replay = new("PROPTASTIC_REPLAY", "false to turn it off, or a failure's replay token", "whether the counterexample the last run saved is tried first, or the one input to run");
    internal static readonly Setting Dir = new("PROPTASTIC_DIR", "a directory", "where counterexamples, events and the manifest go");
    internal static readonly Setting Corpus = new("PROPTASTIC_CORPUS", "a directory, or off", "the corpus, run before the random tries");
    internal static readonly Setting CorpusRecord = new(
        "PROPTASTIC_CORPUS_RECORD", "true or false", "whether each failing input is added to the corpus", OneOf("true", "false"));
    internal static readonly Setting CorpusRekey = new(
        "PROPTASTIC_CORPUS_REKEY", "true or false", "whether stale corpus entries that still decode are written again", OneOf("true", "false"));
    internal static readonly Setting FuzzKeep = new(
        "PROPTASTIC_FUZZ_KEEP", "a whole number", "the most inputs a search keeps for a property, or 0 for none", Whole);
    internal static readonly Setting Models = new("PROPTASTIC_MODELS", "a directory", "where a model named without a path is found");
    internal static readonly Setting Tlc = new("PROPTASTIC_TLC", "the path to tla2tools.jar", "TLC, which checks a spec's invariants");
    internal static readonly Setting ModelUnavailableSkip = new(
        "PROPTASTIC_MODEL_UNAVAILABLE_SKIP", "on or off", "whether a property whose Lean model can't start is skipped rather than failed", OneOf("on", "off"));
    internal static readonly Setting Statistics = new("PROPTASTIC_STATISTICS", "on, true or 1", "whether a passing property prints what Classify counted");
    internal static readonly Setting Tokens = new(
        "PROPTASTIC_TOKENS", "on, true or 1", "whether every failure on an input prints its replay token, not only one no pin or seed can bring back");
    internal static readonly Setting Color = new(
        "PROPTASTIC_COLOR", "auto, always or never", "whether what proptastic prints is in colour", said => said.ToLowerInvariant() is "auto" or "always" or "never");
    internal static readonly Setting Numbers = new(
        "PROPTASTIC_NUMBERS",
        "named or decimal",
        "how a failure writes a whole number at its type's bound or near a power of two",
        OneOf("named", "decimal"));
    internal static readonly Setting Explain = new("PROPTASTIC_EXPLAIN", "1, true or on", "the long form under each how sure: line");
    internal static readonly Setting Agent = new("PROPTASTIC_AGENT", "1, true or on", "a failure printed for a coding agent to read");
    internal static readonly Setting Commands = new("PROPTASTIC_COMMANDS", "proptastic", "which commands a failure's rerun: line is written in");
    internal static readonly Setting Events = new("PROPTASTIC_EVENTS", "false to turn it off", "whether each property writes its event and its manifest line");
    internal static readonly Setting Log = new("PROPTASTIC_LOG", "a file", "a tab-separated line appended for each property run");
    internal static readonly Setting Mutant = new("PROPTASTIC_MUTANT", "a mutant's id", "which mutant this run is testing");
    internal static readonly Setting CorpusMatrix = new("PROPTASTIC_CORPUS_MATRIX", "a file", "on a mutant's run, whether each corpus entry caught it");

    /// <summary>Every setting, in the contract's order.</summary>
    internal static readonly IReadOnlyList<Setting> All =
    [
        Seed, Tries, Shrink, Redraws, Profile, Budget, Certainty, Incomplete, Replay, Dir, Corpus, CorpusRecord, CorpusRekey,
        FuzzKeep, Models, Tlc, ModelUnavailableSkip, Statistics, Tokens, Color, Numbers, Explain, Agent, Commands, Events, Log,
        Mutant, CorpusMatrix,
    ];

    /// <summary>The most chance <c>PROPTASTIC_CERTAINTY</c> takes.</summary>
    private const double LoosestCertainty = 0.05;

    /// <summary>What the setting says, trimmed: null where it's unset or blank.</summary>
    internal string? Said() => Settings.Said(Variable)?.Trim();

    /// <summary>What the setting says, refused where it isn't a value the setting takes.</summary>
    internal string? Checked()
    {
        var said = Said();
        if (said is not null && Accepts is { } accepts && !accepts(said))
        {
            throw new ArgumentException($"proptastic: {Variable} is {said}, and takes {Takes}: {Concept}");
        }
        return said;
    }

    /// <summary>Whether it says <c>1</c>, <c>true</c> or <c>on</c>; off for anything else.</summary>
    internal bool On() => Said()?.ToLowerInvariant() is "1" or "true" or "on";

    /// <summary>Whether it leaves its default on: anything but <c>false</c>.</summary>
    internal bool UnlessFalse() => Said() != "false";

    /// <summary>The whole number it says, checked; null where it says none.</summary>
    internal int? Number() => Checked() is { } said ? int.Parse(said, NumberStyles.None, CultureInfo.InvariantCulture) : null;

    /// <summary>Refuses, as a property starts, any setting that says a value it doesn't take.</summary>
    internal static void CheckAll()
    {
        foreach (var setting in All)
        {
            setting.Checked();
        }
    }

    private static bool Whole(string said) => int.TryParse(said, NumberStyles.None, CultureInfo.InvariantCulture, out _);

    private static bool Chance(string said) =>
        double.TryParse(said, NumberStyles.Float, CultureInfo.InvariantCulture, out var chance) && chance is > 0 and <= LoosestCertainty;

    private static Func<string, bool> OneOf(params string[] words) => said => words.Contains(said, StringComparer.Ordinal);
}
