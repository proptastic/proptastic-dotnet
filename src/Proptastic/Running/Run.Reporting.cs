using System;
using System.Collections.Generic;
using System.Linq;
using Proptastic.Choices;
using Proptastic.Explain;
using Proptastic.Files;
using Proptastic.Report;
using Proptastic.Stateful;

namespace Proptastic.Running;

/// <summary>A failure shrunk, explained and told: the counterexample, its facts and its warnings, as every edition prints it.</summary>
internal sealed partial class Run
{
    /// <summary>
    /// The failure <paramref name="message"/> reports, its cause <paramref name="thrown"/>; but a
    /// check that returned false caused it alone, as the message says, so it has no cause to show.
    /// </summary>
    private static PropertyFailedException Failed(string message, Exception thrown) =>
        thrown is ReturnedFalse ? new(message) : new(message, thrown);

    /// <summary>
    /// A failure, replayed once and shrunk, or flaky and not, saved to replay first next time,
    /// reported, its header saying how and from which seed it was <paramref name="found"/>, and
    /// told in its event.
    /// </summary>
    private PropertyFailedException Reporting(
        Failed failed, Found found, (Keeping? Keeping, Telling Telling) files, (int Tries, int Discarded, bool FromCorpus) count)
    {
        var shrinking = found.By == FoundBy.Token ? Unshrunk(failed) : Shrunk(failed, AgainFor(found.Seed));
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

    /// <summary><paramref name="failed"/> as it was found: a replay token's input, or any with <c>PROPTASTIC_SHRINK=false</c>.</summary>
    private static Shrinking Unshrunk(Failed failed) => new(failed, 0, Flaky: false) { Shrank = false };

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
            return Unshrunk(found);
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
        var header = $"{asked.Shown} {found.Header(shrinking.Flaky)}";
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
        var token = Token.Of(SearchedId, failed.Drawn.Choices, failed.Tzdb);
        var rerun = RerunOf(found);
        facts.AddRange(Again(found, pin, token, rerun));
        var rendered = Block.Of(header, facts, Warnings((found, shrinking.Flaky), explained), Settings.Width()) + StatisticsOf(found);
        var said = new Said(rendered, counterexample, free, pin?.Value, rerun) { Token = token };
        return (Failed(Agent.Shown(Led(rendered, failed.Thrown), found.Verdict), failed.Thrown), said);
    }

    /// <summary>The line that reruns the failure from its seed: none where the chain fixes it, nor for a replay token's input, which no seed drew.</summary>
    private string? RerunOf(Found found) =>
        asked.Seed is null && found.By != FoundBy.Token ? Rerun.Line(asked.Identity, found.Seed, Hosts.Of(asked.Tests)) : null;

    /// <summary>
    /// The facts that bring the input back: its pin, or its seed's where it has no source form, but
    /// for a replay token's input, which no seed drew; its replay line, where neither would; and
    /// the rerun line.
    /// </summary>
    private IEnumerable<Fact> Again(Found found, Fact? pin, Token? token, string? rerun)
    {
        if (pin is not null || found.By != FoundBy.Token)
        {
            yield return pin ?? SeedPin(found.Seed);
        }
        if (token is not null && Replays(found, pin is not null, token.ToString().Length))
        {
            yield return new Fact("replay", Rerun.Replay(asked.Identity, token, Hosts.Of(asked.Tests)));
        }
        if (rerun is not null)
        {
            yield return new Fact("rerun", rerun);
        }
    }

    /// <summary>
    /// Whether a failure prints its replay token, <paramref name="length"/> characters long: where
    /// its pin or its seed can't bring the input back, as it has no source form, or came from what
    /// this machine kept, a search or a token, unless it's too long to copy; or on every one with
    /// <c>PROPTASTIC_TOKENS=on</c> (decision 226).
    /// </summary>
    private static bool Replays(Found found, bool pinned, int length) =>
        Setting.Tokens.On() || (length <= Token.ShownAtMost && !(pinned && found.By == FoundBy.Seed));

    /// <summary>The failure's first fact: a stateful test's shrunk steps, else its counterexample, shrunk or not.</summary>
    private Fact FirstFact(Shrinking shrinking, Explained explained)
    {
        var failed = shrinking.Failed;
        if (failed.Thrown is Traced traced)
        {
            return new Fact(shrinking.Shrank ? "shrunk steps" : "steps", traced.Trace.Text());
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
    /// counterexample or a replay token replayed under another tz database than its own, then the first
    /// draw it names that has no name (decision 189).
    /// </summary>
    private List<string> Warnings((Found Found, bool Flaky) failure, Explained explained)
    {
        var warnings = new List<string>();
        if (failure.Flaky)
        {
            warnings.Add(FlakyWarning);
        }
        if ((failure.Found.By == FoundBy.Token ? TzDatabase.OtherThanToken(savedUnder) : TzDatabase.OtherThan(savedUnder)) is { } otherTzdb)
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
        if (NonNull.All(written) is not { } every)
        {
            return null;
        }
        if (Dialect.Current is { } dialect)
        {
            return dialect.Pin(every, asked.Names).Rendered(0, 0, Settings.Width());
        }
        var named = every.Select((value, place) =>
            asked.Names[place] is { } name && values.Length > 1 ? new Field($"/* {name} */ ", value) : value);
        return new Items(".Example(", [.. named], ")").Rendered(0, 0, Settings.Width());
    }
}
