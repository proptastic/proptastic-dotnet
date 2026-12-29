using System;
using System.Collections.Generic;
using System.Linq;
using Proptastic.Report;
using Proptastic.Running;

namespace Proptastic.Stateful;

/// <summary>
/// The states runs of steps end at, for <c>.InEveryState(…)</c> (decision 223), told apart by what
/// the test's function, <paramref name="given"/>, gives of each, by <c>Equals</c>, and visited in at
/// most <paramref name="most"/> runs. It watches each run as a spec the steps follow does, and
/// tells that spec too.
/// </summary>
internal sealed class Places<TState>(Func<TState, object?> given, int most = Exhaustive.Most) : IPlaces
{
    private readonly Dictionary<Given, int> places = [];
    private readonly List<Given> states = [];
    private IReadOnlyList<Said> taken = [];
    private TState? state;

    /// <summary>What the last run ended at: null where none has since it was asked for.</summary>
    private Given? last;

    /// <summary>What the test's function gave of a state.</summary>
    private sealed record Given(object? State);

    /// <summary>What watches each run: <paramref name="also"/>, a spec the steps follow, then this.</summary>
    internal Watching<TState> Watching(Watching<TState>? also) => new(
        start =>
        {
            also?.Start(start);
            (state, taken, last) = (start, [], null);
        },
        (now, steps, drawn) =>
        {
            also?.Step(now, steps, drawn);
            (state, taken) = (now, [.. steps]);
        })
    {
        End = () =>
        {
            also?.End();
            // a run that ends has started
            last = new Given(given(state!));
        },
    };

    /// <inheritdoc/>
    public int Most => most;

    /// <inheritdoc/>
    public int? Place()
    {
        var ended = last;
        last = null;
        if (ended is null)
        {
            return null;
        }
        if (places.TryGetValue(ended, out var known))
        {
            return known;
        }
        places[ended] = states.Count;
        states.Add(ended);
        return states.Count - 1;
    }

    /// <inheritdoc/>
    public string Text(int place) => Shown.Of(states[place].State).Flat;

    /// <inheritdoc/>
    public IReadOnlyList<string> Taken() => [.. taken.Select(said => said.Shown.Flat)];
}
