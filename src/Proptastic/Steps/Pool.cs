using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Proptastic.Report;

namespace Proptastic.Stateful;

/// <summary>A handle drawn that isn't live in the run taking the step, as the step that kept it was deleted, or one dropped it: the step is skipped.</summary>
internal sealed class NotLive : Exception
{
}

/// <summary>Handles of one name that hold another type than a step draws them as: the step fails.</summary>
internal sealed class HandleTypes(string name, object? held, Type drawn) : Exception(
    $"proptastic: the handles {Escaping.Quoted(name)} hold {Types.Named(held?.GetType() ?? typeof(object))}, "
    + $"and a step draws them as {Types.Named(drawn)}: give each name one type");

/// <summary>
/// The handles one run of steps kept, by their name, numbered in the order kept, from 1, and
/// which are live: a step drops one with <c>Drop</c>. Each run has its own, so a replay keeps
/// its own values under the same numbers. It's the flow's while it takes a step, and keeps
/// what it keeps behind a lock, as a step may keep or drop from another thread.
/// </summary>
internal sealed class Pool
{
    private static readonly AsyncLocal<Pool?> Taking = new();

    private readonly ThreadingLock gate = new();
    private readonly Dictionary<string, List<object?>> kept = [];
    private readonly HashSet<KeptHandle> dropped = [];

    /// <summary>What the step being taken kept, in order.</summary>
    private readonly List<KeptHandle> byTheStep = [];

    /// <summary>The pool of the step being taken in this flow, if one is.</summary>
    internal static Pool? Current => Taking.Value;

    /// <summary>Keeps <paramref name="value"/> as the next of <paramref name="name"/>'s handles.</summary>
    internal void Keep(object? value, string name)
    {
        lock (gate)
        {
            if (!kept.TryGetValue(name, out var values))
            {
                values = [];
                kept[name] = values;
            }
            values.Add(value);
            byTheStep.Add(new KeptHandle(name, values.Count));
        }
    }

    /// <summary>Drops each of <paramref name="name"/>'s handles whose value is <paramref name="equal"/>.</summary>
    internal void Drop(string name, Func<object?, bool> equal)
    {
        lock (gate)
        {
            var values = kept.GetValueOrDefault(name) ?? [];
            for (var place = 0; place < values.Count; place++)
            {
                if (equal(values[place]))
                {
                    dropped.Add(new KeptHandle(name, place + 1));
                }
            }
        }
    }

    /// <summary>The numbers of <paramref name="name"/>'s live handles, in the order they were kept.</summary>
    internal List<int> Live(string name)
    {
        lock (gate)
        {
            var count = kept.GetValueOrDefault(name)?.Count ?? 0;
            return [.. Enumerable.Range(1, count).Where(number => !dropped.Contains(new KeptHandle(name, number)))];
        }
    }

    /// <summary>The value <paramref name="handle"/> names, boxed, while it's live; null when it isn't.</summary>
    internal Boxed? Value(KeptHandle handle)
    {
        lock (gate)
        {
            var values = kept.GetValueOrDefault(handle.Name) ?? [];
            var live = handle.Number >= 1 && handle.Number <= values.Count && !dropped.Contains(handle);
            return live ? new Boxed(values[handle.Number - 1]) : null;
        }
    }

    /// <summary>
    /// Takes <paramref name="take"/> with this pool as the flow's, keeping what it keeps here:
    /// the handles it kept, in order, and what it threw, if it threw.
    /// </summary>
    internal (List<KeptHandle> Kept, Exception? Thrown) Taken(Action take)
    {
        var outer = Taking.Value;
        Taking.Value = this;
        Exception? thrown = null;
        try
        {
            take();
        }
        // A step's own failure is what the run reports, whatever it is.
#pragma warning disable CA1031
        catch (Exception failure)
#pragma warning restore CA1031
        {
            thrown = failure;
        }
        finally
        {
            Taking.Value = outer;
        }
        lock (gate)
        {
            List<KeptHandle> made = [.. byTheStep];
            byTheStep.Clear();
            return (made, thrown);
        }
    }
}

/// <summary>A value kept, which may be null.</summary>
internal sealed record Boxed(object? Value);
