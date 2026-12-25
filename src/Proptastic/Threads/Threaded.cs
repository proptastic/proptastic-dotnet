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
/// threads by lowering one choice to 0. Steps that draw from the state or from handles draw on a
/// state the first steps are taken on as they're drawn; a thread's are drawn on it too, and not
/// taken. On it, each step's precondition is checked before its arguments, so a domain can rely
/// on it: a step whose precondition doesn't hold draws none and isn't placed. A thread's step that
/// is placed has its precondition checked again on each schedule, on the state it's taken on.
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
            var drawing = steps.AsItGoes ? new FirstDrawing<TState>(steps) : null;
            var mean = Average * (count + 1);
            var another = mean / (mean + 1);
            for (var left = LongestPart * (count + 1); left > 0; left--)
            {
                var flag = source.Mark;
                if (!source.Flag(another))
                {
                    break;
                }
                Drawn(source, source.Open(Label.Step, flag), parts, drawing);
            }
            return new Threaded<TState>(parts[0], [.. parts.Skip(1)]);
        }
        finally
        {
            source.Close(span);
        }
    }

    /// <summary>
    /// One step, its part, pick and arguments in <paramref name="step"/>'s span, kept unless its
    /// part is full, or its precondition doesn't hold on <paramref name="drawing"/>'s state; a
    /// first step kept is taken on it.
    /// </summary>
    private void Drawn(Source source, int? step, List<List<DrawnStep<TState>>> parts, FirstDrawing<TState>? drawing)
    {
        var part = (int)source.Choice((ulong)(parts.Count - 1));
        var pick = steps.Kinds[(int)source.Choice((ulong)(steps.Kinds.Count - 1))];
        var drawn = drawing is null ? pick.Draw(source, null) : drawing.Draw(source, pick);
        source.Close(step);
        if (drawn is not null && parts[part].Count < LongestPart)
        {
            parts[part].Add(drawn);
            if (part == 0)
            {
                drawing?.Take(drawn);
            }
        }
    }
}

/// <summary>The state the first steps of a run on threads are taken on as they're drawn, with their handles, until one fails.</summary>
internal sealed class FirstDrawing<TState>(Steps<TState> steps)
{
    private readonly StepDrawing drawing = new(steps.Start(), new Pool());
    private bool failed;

    /// <summary><paramref name="kind"/> drawn on the state, its arguments from it; null, drawing none, where its precondition doesn't hold.</summary>
    internal DrawnStep<TState>? Draw(Source source, Kind<TState> kind) =>
        kind.Allows((TState)drawing.State!) ? kind.Draw(source, drawing) : null;

    /// <summary>Takes <paramref name="drawn"/> on the state. Once one fails, the steps after it draw on the state it left, and its failure comes up when the run is played.</summary>
    internal void Take(DrawnStep<TState> drawn)
    {
        if (!failed)
        {
            failed = StepsTaken.Took(steps, drawn, (TState)drawing.State!, drawing.Pool).Thrown is not null;
        }
    }
}
