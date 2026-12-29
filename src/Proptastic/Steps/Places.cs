using System;
using System.Collections.Generic;
using System.Linq;
using Proptastic.Report;
using Proptastic.Running;

namespace Proptastic.Stateful;

/// <summary>
/// The states runs of steps end at, for <c>.InEveryState(…)</c> (decision 223), told apart by what
/// the test's function, <paramref name="given"/>, gives of each, by <c>Equals</c>, and visited in at
/// most <paramref name="most"/> runs, which walk on after
/// <see cref="WalksAfter"/>. It watches each run as a spec the steps follow does, and tells that
/// spec too.
/// </summary>
internal sealed class Places<TState>(Func<TState, object?> given, int most = Exhaustive.Most) : IPlaces, IStanding
{
    private readonly Dictionary<Given, int> places = [];
    private readonly List<Given> states = [];
    private IReadOnlyList<SaidLater> taken = [];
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
            // the run's own list, which grows as it goes
            (state, taken) = (now, steps);
        })
    {
        End = () =>
        {
            also?.End();
            // a run that ends has started
            last = new Given(given(state!));
        },
        Drew = (source, from) =>
        {
            if (Graph.Stepped(source, from, this) is { } asks)
            {
                source.GoOn(asks);
            }
        },
    };

    /// <inheritdoc/>
    public int Most => most;

    /// <inheritdoc/>
    public StateGraph Graph { get; } = new(most);

    /// <inheritdoc/>
    public int WalksAfter { get; init; } = Exhaustive.Most;

    /// <inheritdoc/>
    public bool Marked => Trying.Current is { Labels.Count: > 0 };

    /// <inheritdoc/>
    // a run that has drawn a step has started
    public int Ending() => PlaceOf(new Given(given(state!)));

    /// <inheritdoc/>
    public int Passing()
    {
        var at = -1;
        // the run doesn't end here, so it marks nothing here
        new Trying().During(() => at = places.GetValueOrDefault(new Given(given(state!)), -1));
        return at;
    }

    /// <inheritdoc/>
    public int? Place()
    {
        var ended = last;
        last = null;
        return ended is null ? null : PlaceOf(ended);
    }

    private int PlaceOf(Given ended)
    {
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
    public IReadOnlyList<string> Taken() => [.. taken.Select(later => later.Said.Shown.Flat)];
}
