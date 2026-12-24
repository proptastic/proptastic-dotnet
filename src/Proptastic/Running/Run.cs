using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Proptastic.Choices;
using Proptastic.Explain;
using Proptastic.Files;
using Proptastic.Random;
using Proptastic.Report;

namespace Proptastic.Running;

/// <summary>What a property's check runs: how it draws its inputs and runs its body, and what it was asked.</summary>
internal sealed record Asked(
    string Test,
    Func<Source, object?[]> Draw,
    Action<object?[]> Body,
    IReadOnlyList<string?> Names,
    IReadOnlyList<object?[]> Examples,
    Seed? Seed,
    int? Tries,
    Assembly Tests,
    Identity? Identity = null,
    string File = "",
    string Shape = "");

/// <summary>What the explain phase said: the draws that didn't matter, and each draw with its parts that didn't left out, null for one with none.</summary>
internal sealed record Explained(IReadOnlyList<int> Free, IReadOnlyList<Spelled?> Elided)
{
    internal static readonly Explained Nothing = new([], []);
}

/// <summary>A try that failed: its choices, the values drawn from them and its fault.</summary>
internal sealed record Failed(Typed Drawn, object?[] Values, Fault Fault, Exception Thrown);

/// <summary>
/// One run of a property: its examples, then its random tries from a stream keyed on the test's
/// name, and on a failure, the shrink and the failure as every edition prints it.
/// </summary>
internal sealed class Run(Asked asked)
{
    /// <summary>The most a filter may reject for each try asked for before the run gives up.</summary>
    private const int DiscardsPerTry = 10;

    /// <summary>A width no counterexample reaches, so it's written on one line, as a corpus entry keeps it.</summary>
    private const int Unbroken = 1 << 20;

    /// <summary>Runs the property, and throws a <see cref="PropertyFailedException"/> where it fails.</summary>
    internal void Check()
    {
        ExamplesPass();
        var keeping = Keeping.For(asked);
        SavedPasses(keeping);
        var seed = asked.Seed ?? Settings.SeedSaid() ?? Fresh();
        var inputs = new Inputs(Entries(keeping), new SplitMix64(Streams.StreamSeed(seed, asked.Test)));
        var tries = Settings.TriesSaid() ?? asked.Tries ?? Settings.TriesByDefault;
        // Corpus entries are among the tries, as in the local profile; with none asked for, every entry runs.
        var limit = tries > 0 ? tries : inputs.Entries;
        var (tried, discarded) = (0, 0);
        while (tried < limit)
        {
            var source = inputs.Next();
            var outcome = Tried(source);
            if (source.Rejected is not null)
            {
                discarded++;
                GiveUpPast(discarded, limit, tried);
                continue;
            }
            tried++;
            if (outcome is { } failed)
            {
                throw Found(failed, ($"failed after {Counted(tried, "try", "tries")}", seed), keeping);
            }
        }
    }

    /// <summary>A seed drawn afresh, for a run nothing gives one.</summary>
    private static Seed Fresh() => new((ulong)System.Random.Shared.NextInt64() ^ ((ulong)System.Random.Shared.Next() << 63));

    private static IReadOnlyList<Entry> Entries(Keeping? keeping) => keeping?.Entries() ?? [];

    /// <summary>The counterexample the last run saved, first: it fails the property again, or it goes.</summary>
    private void SavedPasses(Keeping? keeping)
    {
        if (keeping?.Saved() is not { } saved)
        {
            return;
        }
        if (Tried(Source.Spanned(saved.Choices.Choices)) is { } failed)
        {
            throw Found(failed, ("failed on its saved counterexample", saved.Seed), keeping);
        }
        keeping.Passed();
    }

    /// <summary>
    /// A failure, shrunk, saved to replay first next time, and reported, its header saying
    /// <paramref name="run"/>'s how and seed.
    /// </summary>
    private PropertyFailedException Found(Failed failed, (string How, Seed Seed) run, Keeping? keeping)
    {
        var shrunk = Shrunk(failed);
        keeping?.Save(run.Seed, new ChoiceSequence(shrunk.Drawn.Choices));
        keeping?.Record(new ChoiceSequence(shrunk.Drawn.Choices), () => Counterexample(shrunk.Values, width: Unbroken));
        var smaller = !shrunk.Drawn.Choices.SequenceEqual(failed.Drawn.Choices);
        return Reported(shrunk, run, smaller ? WhatMattered(shrunk, run.Seed) : Explained.Nothing);
    }

    private void ExamplesPass()
    {
        for (var place = 0; place < asked.Examples.Count; place++)
        {
            var example = asked.Examples[place];
            if (Attempt(example) is { } thrown)
            {
                var header = $"{asked.Test} failed on example {place + 1} of {asked.Examples.Count}";
                var facts = new List<Fact> { new("counterexample", Counterexample(example)) };
                throw new PropertyFailedException(Block.Of(header, facts, Settings.Width()), thrown);
            }
        }
    }

    private void GiveUpPast(int discarded, int tries, int tried)
    {
        if (discarded > tries * DiscardsPerTry)
        {
            throw new PropertyFailedException(
                $"proptastic: {asked.Test} gave up after {Counted(tried + discarded, "try", "tries")}: "
                + $"a filter rejected {discarded:N0} of them. Draw values the filter keeps, or loosen it.");
        }
    }

    /// <summary>What drawing from <paramref name="source"/> and running the body came to: the failure, if it failed.</summary>
    private Failed? Tried(Source source)
    {
        var values = asked.Draw(source);
        if (source.Refusal is { } refusal)
        {
            throw new ArgumentException(refusal);
        }
        if (source.Rejected is not null || Attempt(values) is not { } thrown)
        {
            return null;
        }
        return new Failed(source.Typed, values, Fault.Of(thrown, asked.Tests), thrown);
    }

    private Exception? Attempt(object?[] values)
    {
        try
        {
            asked.Body(values);
            return null;
        }
        catch (Exception thrown) when (thrown is not PropertyFailedException)
        {
            return thrown;
        }
    }

    /// <summary>The smallest failure the shrinker finds from <paramref name="found"/> that fails the same way.</summary>
    private Failed Shrunk(Failed found)
    {
        var start = Source.Spanned(found.Drawn.Choices);
        if (Tried(start) is not { } again)
        {
            return found;
        }
        var result = Shrinker.Shrink(again.Drawn, candidate =>
        {
            var source = Source.Spanned(candidate);
            var tried = Tried(source);
            return tried is not null && tried.Fault.Same(found.Fault) ? Ran.Failing(tried.Drawn) : Ran.Passing(source.Drew);
        });
        var smallest = Tried(Source.Spanned(result.Choices.Choices));
        return smallest is not null && smallest.Fault.Same(found.Fault) ? smallest : found;
    }

    private PropertyFailedException Reported(Failed failed, (string How, Seed Seed) run, Explained explained)
    {
        var header = $"{asked.Test} {run.How} (seed {run.Seed})";
        var facts = new List<Fact> { new("shrunk counterexample", Counterexample(failed.Values, explained.Elided)) };
        if (explained.Free.Count > 0)
        {
            facts.Add(new Fact("fails for any", Draws.Named(explained.Free, asked.Names)));
        }
        if (Pin(failed.Values) is { } pin)
        {
            facts.Add(new Fact("pin it", pin));
        }
        if (asked.Seed is null && Rerun.Line(asked.Identity, run.Seed, Hosts.Of(asked.Tests)) is { } rerun)
        {
            facts.Add(new Fact("rerun", rerun));
        }
        var unnamed = Draws.Unnamed(explained.Free, asked.Names) is { } draw
            ? $"\n! {draw} has no name: name it in the check's parameters, or name its domain with .Named(\"…\")"
            : "";
        return new PropertyFailedException(Block.Of(header, facts, Settings.Width()) + unnamed, failed.Thrown);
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
        var redrawing = new Redrawing(source => CameOut(source, shrunk.Fault), shrunk.Drawn.Choices, seed.Value, Settings.Redraws());
        var free = Draws.Free(redrawing, shrunk.Drawn.Spans);
        var drawn = Forms(shrunk.Drawn.Choices);
        return new Explained(free, Parts.Elided(redrawing, (drawn, shrunk.Drawn.Spans), free));
    }

    /// <summary>How a try on <paramref name="source"/> came out against the shrunk input's <paramref name="fault"/>.</summary>
    private Outcome CameOut(Source source, Fault fault)
    {
        var values = asked.Draw(source);
        if (source.Rejected is not null)
        {
            return Outcome.Rejected;
        }
        if (Attempt(values) is not { } thrown || !Fault.Of(thrown, asked.Tests).Same(fault))
        {
            return Outcome.Passed;
        }
        return new Outcome(Came.Failed, Forms(source.Choices.Choices));
    }

    /// <summary>Each draw as a failure prints it, drawn again from <paramref name="choices"/>, as the check may change what it's handed.</summary>
    private List<Spelled> Forms(IReadOnlyList<Choice> choices) => [.. asked.Draw(Source.Replay(choices)).Select(Shown.Of)];

    /// <summary>The line that runs this input first, written in C#, each value named where there are more than one.</summary>
    private string? Pin(object?[] values)
    {
        var written = values.Select(Shown.Written).ToList();
        if (written.Any(value => value is null))
        {
            return null;
        }
        var named = written.Select((value, place) =>
            asked.Names[place] is { } name && values.Length > 1 ? new Field($"/* {name} */ ", value!) : value!);
        return new Items(".Example(", [.. named], ")").Rendered(0, 0, Settings.Width());
    }

    /// <summary><c>1 try</c>, <c>1,024 tries</c>.</summary>
    internal static string Counted(int count, string one, string many) =>
        count.ToString("N0", CultureInfo.InvariantCulture) + " " + (count == 1 ? one : many);
}
