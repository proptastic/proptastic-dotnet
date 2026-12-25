using System;
using System.Globalization;
using System.Threading;
using Proptastic.Running;

namespace Proptastic.Search;

/// <summary>
/// How <c>fuzz</c> arms one property's check to search, through the environment of the test
/// process it starts, as nothing else reaches into it: <c>PROPTASTIC_FUZZ</c>, the property's
/// id as the manifest has it, and <c>PROPTASTIC_FUZZ_SEED</c>, the seed of its search. Not
/// settings a person sets: <c>fuzz</c> sets them on the one process it runs a property's test in.
/// </summary>
internal sealed record Arming(string Property, Seed? Seed)
{
    /// <summary>The variable that arms a search.</summary>
    internal const string Variable = "PROPTASTIC_FUZZ";

    /// <summary>The variable that seeds it.</summary>
    internal const string SeedVariable = "PROPTASTIC_FUZZ_SEED";

    /// <summary>The search the environment arms; null where none is. A seed that isn't one is refused, as <c>PROPTASTIC_SEED</c>'s is.</summary>
    internal static Arming? Read()
    {
        if (Settings.Said(Variable)?.Trim() is not { } property)
        {
            return null;
        }
        if (Settings.Said(SeedVariable)?.Trim() is not { } said)
        {
            return new Arming(property, null);
        }
        return new Arming(property, Proptastic.Seed.Parse(said) ?? throw new ArgumentException(Proptastic.Seed.Refusal(said, SeedVariable)));
    }
}

/// <summary>
/// A search armed for one property, and its answers. Where <c>fuzz</c> rewrote the code under
/// test with probes, the search is coverage-guided (decision 69), its <see cref="Guide"/> saying
/// each input; else it's unguided, each input drawn at random as a run's tries are, and every
/// count of branches it says is 0. Either way it runs until its budget, its tries or a
/// <c>STOP</c> ends it.
/// </summary>
internal sealed class Armed(IAnswers answers, string property, Seed seed)
{
    /// <summary>How often a search says how far it's got.</summary>
    internal static readonly TimeSpan Every = TimeSpan.FromSeconds(1);

    /// <summary>Where the searches started in this flow answer: the process's own, unless a test says.</summary>
    private static readonly AsyncLocal<Func<IAnswers?>?> Wired = new();

    /// <summary>Whether the process's search has been taken: a process searches once.</summary>
    private static int taken;

    /// <summary>The seed the search's inputs are drawn from.</summary>
    internal Seed Seed => seed;

    /// <summary>What the search's inputs have reached, once it's started.</summary>
    internal Reached Reached { get; private set; } = new(0);

    /// <summary>What the search tries next, where it's guided; null where nothing is counted.</summary>
    internal Guide? Guide { get; private set; }

    /// <summary>Whether it's been told to stop.</summary>
    internal bool Stopping => answers.Stopping;

    /// <summary>
    /// The search the environment arms for the property <paramref name="id"/>: null for another
    /// property, or once the process has searched.
    /// </summary>
    internal static Armed? Taken(string id)
    {
        if (Arming.Read() is not { } arming || arming.Property != id)
        {
            return null;
        }
        var answers = Wired.Value is { } wired ? wired() : Interlocked.Exchange(ref taken, 1) == 0 ? new Stdio() : null;
        if (answers is null)
        {
            return null;
        }
        var seed = arming.Seed ?? new Seed((ulong)System.Random.Shared.NextInt64() ^ ((ulong)System.Random.Shared.Next() << 63));
        return new Armed(answers, id, seed);
    }

    /// <summary>Answers to what <paramref name="answers"/> gives in what follows, until disposed: a test's own.</summary>
    internal static IDisposable Answering(Func<IAnswers?> answers)
    {
        var outer = Wired.Value;
        Wired.Value = answers;
        return new Restore(() => Wired.Value = outer);
    }

    /// <summary>
    /// <c>STARTED</c>, the property, and the probes the code under <paramref name="tests"/> has
    /// loaded; guided from the inputs <paramref name="from"/> where any are, by changes drawn from
    /// a stream keyed on the search's seed.
    /// </summary>
    internal void Started(System.Reflection.Assembly tests, System.Collections.Generic.IReadOnlyList<Choices.Choice[]> from)
    {
        Reached = new Reached(Probes.Loaded(tests));
        Guide = Reached.Counting ? new Guide(new Random.Splittable(seed.Value), from) : null;
        answers.Say("STARTED", property, Said(Reached.Loaded));
    }

    /// <summary><c>PROGRESS</c>: the tries, those not discarded, the inputs kept, the features, and the branches reached and loaded.</summary>
    internal void Progress(Count count) =>
        answers.Say("PROGRESS", All(count), Said(count.Tried), Said(KeptCount), Said(Reached.Features), Said(Reached.Branches), Said(Reached.Loaded));

    /// <summary><c>SEARCHED</c>: the search ran to its end and found nothing; the tries, those not discarded, the inputs kept, and the branches reached and loaded.</summary>
    internal void Searched(Count count) =>
        answers.Say("SEARCHED", All(count), Said(count.Tried), Said(KeptCount), Said(Reached.Branches), Said(Reached.Loaded));

    /// <summary><c>FOUND</c>, the counterexample's id, <c>-</c> where none was saved, and the tries it took.</summary>
    internal void Found(string? id, Count count) => answers.Say("FOUND", id ?? "-", All(count));

    /// <summary><c>ERROR</c>: the property <paramref name="name"/> failed before its search, on an example or its saved counterexample, with the first line of what it said.</summary>
    internal void FailedBefore(string name, string message)
    {
        // A failure led by its source line, decision 191's, says its header after it.
        var after = message.IndexOf("\n\n", StringComparison.Ordinal);
        var report = message.StartsWith("↳ ", StringComparison.Ordinal) && after >= 0 ? message[(after + 2)..] : message;
        var first = report.Split('\n')[0].TrimEnd('\r');
        answers.Say("ERROR", $"{name} failed before its search: {first}");
    }

    /// <summary><c>ERROR</c>: the search ended for a reason that isn't a counterexample, such as a filter that gave up.</summary>
    internal void WentWrong(string message) => answers.Say("ERROR", message.Split('\n')[0].TrimEnd('\r'));

    private int KeptCount => Guide?.Kept.Count ?? 0;

    private static string All(Count count) => Said(count.Tried + count.Discarded);

    private static string Said(long number) => number.ToString(CultureInfo.InvariantCulture);

    private sealed class Restore(Action restore) : IDisposable
    {
        public void Dispose() => restore();
    }
}
