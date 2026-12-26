using System;
using System.Collections.Generic;
using System.Linq;
using Proptastic.Choices;

namespace Proptastic.Evaluating;

/// <summary>Choices read back, and ordered as the shrinker orders them.</summary>
internal static class Replays
{
    /// <summary>Choices of <paramref name="values"/>, each to be read under the bound it's drawn with.</summary>
    internal static Choice[] ReadAs(IEnumerable<ulong> values) => [.. values.Select(value => new Choice(value, ulong.MaxValue))];

    /// <summary>Shorter first, then the lower values, place by place.</summary>
    internal static int Shortlex(IReadOnlyList<Choice> one, IReadOnlyList<Choice> other)
    {
        if (one.Count != other.Count)
        {
            return one.Count.CompareTo(other.Count);
        }
        for (var at = 0; at < one.Count; at++)
        {
            if (one[at].Value != other[at].Value)
            {
                return one[at].Value.CompareTo(other[at].Value);
            }
        }
        return 0;
    }

    /// <summary>What <paramref name="choices"/> draw, with the choices it read; null where the domain throws on them.</summary>
    internal static (T Value, Choice[] Choices)? Replayed<T>(Domain<T> domain, IReadOnlyList<Choice> choices)
    {
        var source = Source.Replay(choices);
        try
        {
            var value = source.Draw(domain);
            return (value, [.. source.Choices.Choices]);
        }
#pragma warning disable CA1031 // A draw that throws on choices the shrinker never made is one that can't be drawn: any exception says so, as Rust's catches any panic.
        catch (Exception)
#pragma warning restore CA1031
        {
            return null;
        }
    }

    /// <summary>The choices as a run's file writes them.</summary>
    internal static string Text(IEnumerable<Choice> choices) => new ChoiceSequence(choices).Text;

    /// <summary>The simplest choices that draw <paramref name="input"/> by the ways, if any do.</summary>
    internal static Choice[]? ChoicesOf<TInput, TWay>(IWays<TInput, TWay> ways, TWay way, Planted<TInput> task, TInput input)
        where TInput : class
    {
        var domain = ways.Inputs(way, task);
        Choice[]? simplest = null;
        foreach (var spelled in ways.Spellings(way, task, input))
        {
            if (Replayed(domain, ReadAs(spelled)) is var (found, choices) && found.Equals(input)
                && (simplest is null || Shortlex(choices, simplest) < 0))
            {
                simplest = choices;
            }
        }
        return simplest;
    }
}
