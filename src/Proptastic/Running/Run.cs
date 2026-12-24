using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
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
    Assembly Tests);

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

    /// <summary>Runs the property, and throws a <see cref="PropertyFailedException"/> where it fails.</summary>
    internal void Check()
    {
        ExamplesPass();
        var seed = asked.Seed ?? Settings.SeedSaid() ?? new Seed((ulong)System.Random.Shared.NextInt64() ^ ((ulong)System.Random.Shared.Next() << 63));
        var tries = Settings.TriesSaid() ?? asked.Tries ?? Settings.TriesByDefault;
        var stream = new SplitMix64(Streams.StreamSeed(seed, asked.Test));
        var (tried, discarded) = (0, 0);
        while (tried < tries)
        {
            var source = Source.Random(stream.Next());
            var outcome = Tried(source);
            if (source.Rejected is not null)
            {
                discarded++;
                GiveUpPast(discarded, tries, tried);
                continue;
            }
            tried++;
            if (outcome is { } failed)
            {
                throw Reported(Shrunk(failed), tried, seed);
            }
        }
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

    private PropertyFailedException Reported(Failed failed, int tries, Seed seed)
    {
        var header = $"{asked.Test} failed after {Counted(tries, "try", "tries")} (seed {seed})";
        var facts = new List<Fact> { new("shrunk counterexample", Counterexample(failed.Values)) };
        if (Pin(failed.Values) is { } pin)
        {
            facts.Add(new Fact("pin it", pin));
        }
        return new PropertyFailedException(Block.Of(header, facts, Settings.Width()), failed.Thrown);
    }

    private string Counterexample(object?[] values)
    {
        var draws = values.Select((value, place) =>
            asked.Names[place] is { } name ? new Field(name + " = ", Shown.Of(value)) : Shown.Of(value));
        return Block.Counterexample([.. draws], Settings.Width());
    }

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
