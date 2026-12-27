using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Proptastic.Choices;
using Proptastic.Random;

namespace Proptastic.Evaluating;

/// <summary>One failure found and shrunk, and how many times shrinking ran the property.</summary>
internal sealed record Ended<TInput>(TInput Before, TInput After, Choice[] Choices, int Runs);

/// <summary>Where a shrink stopped.</summary>
internal enum Verdict
{
    Smallest,

    /// <summary>Short of choices that are simpler, as the shrinker orders them, and draw a smallest one.</summary>
    Early,

    /// <summary>At choices simpler than any that draw a smallest one.</summary>
    Drawing,
}

/// <summary>
/// How one failure's shrink compares with the smallest failures: how far from the printed answer,
/// or the first of the smallest, before and after; how far from the nearest of them, before and
/// after; where it stopped; and the simplest choices that draw a smallest failure, if any do.
/// </summary>
internal sealed record Score((int Before, int After) Printed, (int Before, int After) Nearest, Verdict Verdict, Choice[]? Simplest);

/// <summary>
/// "Evaluating Shrinking" (arXiv 2608.09935): how far from the smallest failure shrinking ends,
/// for each property and planted bug of its programs, as Rust's benchmark measures it, task for
/// task. <c>PROPTASTIC_CHALLENGE_SEEDS=20</c> shrinks a failure from that many seeds for each task,
/// and writes a line for each to <c>PROPTASTIC_CHALLENGE_OUT</c>, tab-separated: the program, the
/// way its inputs are drawn, the property, the bug, the seed, then what <see cref="Line"/> says;
/// and for a miss a second line, <c>Further</c>, with the least change to its choices that would
/// have taken it on, and the choices after it.
/// </summary>
/// <typeparam name="TInput">What a property is given.</typeparam>
/// <typeparam name="TKnown">What a search keeps between tasks.</typeparam>
/// <typeparam name="TWay">The ways to draw it.</typeparam>
internal sealed class Harness<TInput, TKnown, TWay>(IBenchmark<TInput, TKnown> program, IWays<TInput, TWay> ways)
    where TInput : class, ILabels
    where TWay : struct, Enum
{
    /// <summary>How many tries look for a failure, measuring: a red-black tree drawn by its type is seldom valid.</summary>
    private const int Tries = 100_000;

    /// <summary>How many seeds have to find nothing before a task's other seeds aren't tried.</summary>
    private const ulong Hopeless = 3;

    /// <summary>Whether the property fails on <paramref name="input"/>, which must be valid to be given to it.</summary>
    internal bool Fails(Planted<TInput> task, TInput input) => program.Valid(task, input) && !program.Holds(task, input);

    /// <summary>
    /// The first failure of <paramref name="task"/> from <paramref name="seed"/>, and what it shrank
    /// to: found and shrunk as a run does, but with its choices kept.
    /// </summary>
    internal Ended<TInput>? Ended(Planted<TInput> task, TWay way, ulong seed)
    {
        var domain = ways.Inputs(way, task);
        var stream = new SplitMix64(Streams.StreamSeed(new Seed(seed), $"{task.Property} {task.Bug}"));
        // Judged without a throw, unlike a run's tries, as most trees drawn by type aren't valid.
        var tries = Measuring.Seeds is null ? program.EverydayTries : Tries;
        Choice[]? found = null;
        for (var each = 0; each < tries && found is null; each++)
        {
            var source = Source.Random(stream.Next());
            found = Fails(task, source.Draw(domain)) ? source.Typed.Choices : null;
        }
        return found is null ? null : Shrunk(task, domain, found);
    }

    /// <summary>
    /// <paramref name="found"/> shrunk as a run shrinks it, and how many times shrinking ran the
    /// property, as Rust counts them: each candidate drawn, not one whose draw threw.
    /// </summary>
    private Ended<TInput> Shrunk(Planted<TInput> task, Domain<TInput> domain, Choice[] found)
    {
        var runs = 0;
        Ran RanOn(Source source)
        {
            TInput input;
            try
            {
                input = source.Draw(domain, Proptastic.Label.Draw);
            }
#pragma warning disable CA1031 // A candidate whose draw throws fails another way, so it passes, as a run has it.
            catch (Exception)
#pragma warning restore CA1031
            {
                return Ran.Passing(source.Drew);
            }
            runs++;
            return Fails(task, input) ? Ran.Failing(source.Typed) : Ran.Passing(source.Drew);
        }
        var again = RanOn(Source.Spanned(found));
        if (!again.Failed)
        {
            throw new InvalidOperationException($"{Replays.Text(found)} passes when it runs again");
        }
        runs = 0;
        var shrunk = Shrinker.ShrinkRelated(again.Drawn!, candidate => RanOn(Source.Spanned(candidate)), branched: tree => RanOn(Source.Branched(tree)));
        return Ending(domain, found, shrunk.Choices.Choices, runs);
    }

    /// <summary>What <paramref name="found"/> and <paramref name="shrunk"/> draw, and the shrunk input's choices, after <paramref name="runs"/> runs.</summary>
    private static Ended<TInput> Ending(Domain<TInput> domain, Choice[] found, Choice[] shrunk, int runs)
    {
        var (before, _) = Replays.Replayed(domain, found)!.Value;
        var (after, choices) = Replays.Replayed(domain, shrunk)!.Value;
        return new Ended<TInput>(before, after, choices, runs);
    }

    internal Score Scored(Planted<TInput> task, TWay way, Ended<TInput> ended, IReadOnlyList<TInput> smallest)
    {
        int Nearest(TInput input) => smallest.Min(one => Distance.Between(input, one));
        int Printed(TInput input) => Distance.Between(input, smallest[0]);
        var simplest = smallest.Select(input => Replays.ChoicesOf(ways, way, task, input)).OfType<Choice[]>()
            .Aggregate((Choice[]?)null, (least, choices) => least is null || Replays.Shortlex(choices, least) < 0 ? choices : least);
        var verdict = smallest.Contains(ended.After) ? Verdict.Smallest
            : simplest is not null && Replays.Shortlex(simplest, ended.Choices) < 0 ? Verdict.Early
            : Verdict.Drawing;
        return new Score((Printed(ended.Before), Printed(ended.After)), (Nearest(ended.Before), Nearest(ended.After)), verdict, simplest);
    }

    /// <summary>What would have taken a shrink that stopped at <paramref name="ended"/>'s choices further.</summary>
    internal Closer? NextMove(Planted<TInput> task, TWay way, Ended<TInput> ended)
    {
        var domain = ways.Inputs(way, task);
        var values = ended.Choices.Select(choice => choice.Value).ToArray();
        return Moves.Closer(values, candidate =>
            Replays.Replayed(domain, Replays.ReadAs(candidate)) is var (input, choices)
                && Replays.Shortlex(choices, ended.Choices) < 0
                && Fails(task, input));
    }

    /// <summary>The smallest failures of <paramref name="task"/>, the printed one first; none where neither the paper nor we know one that fails.</summary>
    internal List<TInput> Answers(Planted<TInput> task, TKnown known)
    {
        var ours = program.Ours(task);
        if (ours.Count > 0 || task.Printed is not { } printed)
        {
            return [.. ours];
        }
        var all = program.Smallest(task, program.Size(printed), known) ?? [];
        var at = all.IndexOf(printed);
        if (at > 0)
        {
            (all[0], all[at]) = (all[at], all[0]);
        }
        return all;
    }

    /// <summary>
    /// Shrinks the program's tasks, their inputs drawn by <paramref name="way"/>. Where a person
    /// asks to measure, every one from as many seeds, each written; else every few from seed 1,
    /// saying how many end at a smallest failure, for a test to hold to what they do today.
    /// </summary>
    internal int Measure(TWay way)
    {
        var known = program.Known();
        var tasks = program.Tasks();
        if (Measuring.Seeds is { } seeds)
        {
            var (first, step) = Measuring.Part();
            foreach (var task in tasks.Where((_, at) => at >= first && (at - first) % step == 0))
            {
                Printed(task, way, seeds, Answers(task, known));
            }
            return 0;
        }
        return tasks.Where((_, at) => at % program.Everyday == 0)
            .Count(task => Ended(task, way, 1) is { } ended && Answers(task, known).Contains(ended.After));
    }

    /// <summary>Writes a line for each seed's shrink of <paramref name="task"/>.</summary>
    private void Printed(Planted<TInput> task, TWay way, ulong seeds, List<TInput> smallest)
    {
        ulong unsolved = 0;
        // What would have taken each end further, the same however it was reached.
        var further = new Dictionary<TInput, Closer?>();
        for (ulong seed = 1; seed <= seeds; seed++)
        {
            if (seed > Hopeless && unsolved == seed - 1)
            {
                return;
            }
            var place = string.Create(CultureInfo.InvariantCulture, $"{program.Name}\t{way}\t{task.Property}\t{task.Bug}\t{seed}");
            if (Ended(task, way, seed) is not { } ended)
            {
                unsolved++;
                Measuring.Write($"{place}\tUnsolved");
                continue;
            }
            var score = smallest.Count == 0 ? null : Scored(task, way, ended, smallest);
            Measuring.Write($"{place}\t{Line(ended, score)}");
            if (score is { Verdict: not Verdict.Smallest })
            {
                Measuring.Write($"{place}\tFurther\t{Further(further, task, way, ended)}");
            }
        }
    }

    /// <summary>What would have taken <paramref name="ended"/> further, worked out once for each end.</summary>
    private string Further(Dictionary<TInput, Closer?> further, Planted<TInput> task, TWay way, Ended<TInput> ended)
    {
        if (!further.TryGetValue(ended.After, out var closer))
        {
            closer = NextMove(task, way, ended);
            further[ended.After] = closer;
        }
        var choices = string.Join(", ", closer?.Choices ?? []);
        return $"{closer?.Kind ?? "none found"}\t[{choices}]";
    }

    /// <summary>
    /// What a measured task says: the verdict, how far from the printed answer before and after,
    /// how far from the nearest smallest before and after, the runs, the input before and after,
    /// and the choices it ended at, then the simplest that draw a smallest failure.
    /// </summary>
    private static string Line(Ended<TInput> ended, Score? score)
    {
        var shrink = string.Create(CultureInfo.InvariantCulture, $"{ended.Runs}\t{ended.Before}\t{ended.After}\t{Replays.Text(ended.Choices)}");
        if (score is null)
        {
            return $"Unknown\t\t\t\t\t{shrink}\t";
        }
        var simplest = score.Simplest is { } choices ? Replays.Text(choices) : "";
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{score.Verdict}\t{score.Printed.Before}\t{score.Printed.After}\t{score.Nearest.Before}\t{score.Nearest.After}\t{shrink}\t{simplest}");
    }

    /// <summary>Whether the bug planted is the paper's: the printed answer fails, and nothing smaller does. Null where it is; what differs, else.</summary>
    internal string? Differs(Planted<TInput> task, TKnown known)
    {
        if (task.Printed is not { } printed)
        {
            return null;
        }
        var name = $"{task.Property} {task.Bug}: {printed}";
        if (program.Holds(task, printed))
        {
            return $"{name} passes";
        }
        var most = program.Size(printed);
        var smallest = program.Smallest(task, most, known)!;
        return program.Size(smallest[0]) < most ? $"{name} isn't the smallest: {smallest[0]}" : null;
    }

    /// <summary>
    /// Whether the program keeps every property its tasks name with no bug planted, on every input
    /// up to <paramref name="most"/> in size, so a failure is its bug's.
    /// </summary>
    internal bool IsSound(int most)
    {
        var known = program.Known();
        return program.Tasks().All(task => program.Smallest(task with { Bug = "", Printed = null }, most, known) is null);
    }
}

/// <summary>What a person who measures asks for, from the environment, and where the lines go.</summary>
internal static class Measuring
{
    private static readonly object Writing = new();

    /// <summary>How many seeds each task's failure is shrunk from; null every day.</summary>
    internal static ulong? Seeds =>
        Environment.GetEnvironmentVariable("PROPTASTIC_CHALLENGE_SEEDS") is { } said ? ulong.Parse(said, CultureInfo.InvariantCulture) : null;

    /// <summary>
    /// Which of the tasks to measure, the first and how many on the next: every one, or, with
    /// <c>PROPTASTIC_CHALLENGE_PART=2/4</c>, the second of each four, so four processes share them.
    /// </summary>
    internal static (int First, int Step) Part()
    {
        if (Environment.GetEnvironmentVariable("PROPTASTIC_CHALLENGE_PART") is not { } part)
        {
            return (0, 1);
        }
        var said = part.Split('/');
        return (int.Parse(said[0], CultureInfo.InvariantCulture) - 1, int.Parse(said[1], CultureInfo.InvariantCulture));
    }

    /// <summary>Appends <paramref name="line"/> to <c>PROPTASTIC_CHALLENGE_OUT</c>'s file, one writer at a time.</summary>
    internal static void Write(string line)
    {
        var file = Environment.GetEnvironmentVariable("PROPTASTIC_CHALLENGE_OUT") ?? Path.Combine(Path.GetTempPath(), "proptastic-evaluating.tsv");
        lock (Writing)
        {
            File.AppendAllText(file, line + "\n");
        }
    }
}
