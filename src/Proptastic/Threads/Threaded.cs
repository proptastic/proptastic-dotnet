using System.Collections.Generic;
using System.Linq;

namespace Proptastic.Stateful;

/// <summary>
/// A try's steps on threads, as drawn or pinned: those taken first, on one thread, then each
/// thread's. A run is played on every schedule, each time from the same arguments. It has no
/// source form of its own: a failure with no interleaving to show pins its seed.
/// </summary>
internal sealed class Threaded<TState>(IReadOnlyList<DrawnStep<TState>> first, IReadOnlyList<IReadOnlyList<DrawnStep<TState>>> threads)
{
    /// <summary>The most threads.</summary>
    internal const int MostThreads = 8;

    internal IReadOnlyList<DrawnStep<TState>> First => first;

    internal IReadOnlyList<IReadOnlyList<DrawnStep<TState>>> Threads => threads;

    /// <summary>The step <paramref name="call"/> took.</summary>
    internal DrawnStep<TState> Step(Call call) => (call.Thread == Call.First ? first : threads[call.Thread])[call.Number - 1];

    /// <summary>How many steps it drew, first and on each thread, as a failure with no interleaving shows it: <c>1 first, then 2 and 0 steps</c>.</summary>
    public override string ToString() => $"{first.Count} first, then {string.Join(" and ", threads.Select(steps => steps.Count))} steps";
}

/// <summary>
/// The runs a try draws on threads: the first steps, then each thread's. Each step is drawn with
/// the part it's in before it, 0 for the first steps, else its thread's number (decision 109);
/// each part 2 steps on average and at most 5, a step drawn for a full part not kept. So
/// shrinking deletes steps, simplifies arguments, and moves a step from its thread to before the
/// threads by lowering one choice to 0.
/// </summary>
internal sealed class ThreadsDomain<TState>(Steps<TState> steps, int count) : Domain<Threaded<TState>>
{
    /// <summary>The steps a part takes on average.</summary>
    private const double Average = 2.0;

    /// <summary>The most steps a part takes.</summary>
    private const int LongestPart = 5;

    internal override string Shape => $"Steps(…).Threads({count})";

    public override Threaded<TState> Draw(Source source)
    {
        var span = source.Open(Label.Steps);
        try
        {
            var parts = Enumerable.Range(0, count + 1).Select(_ => new List<DrawnStep<TState>>()).ToList();
            var mean = Average * (count + 1);
            var another = mean / (mean + 1);
            for (var left = LongestPart * (count + 1); left > 0; left--)
            {
                var flag = source.Mark;
                if (!source.Flag(another))
                {
                    break;
                }
                Drawn(source, source.Open(Label.Step, flag), parts);
            }
            return new Threaded<TState>(parts[0], [.. parts.Skip(1)]);
        }
        finally
        {
            source.Close(span);
        }
    }

    /// <summary>One step, its part, pick and arguments in <paramref name="step"/>'s span, kept unless its part is full.</summary>
    private void Drawn(Source source, int? step, List<List<DrawnStep<TState>>> parts)
    {
        var part = (int)source.Choice((ulong)(parts.Count - 1));
        var pick = (int)source.Choice((ulong)(steps.Kinds.Count - 1));
        var drawn = steps.Kinds[pick].Draw(source, null);
        source.Close(step);
        if (parts[part].Count < LongestPart)
        {
            parts[part].Add(drawn);
        }
    }
}
