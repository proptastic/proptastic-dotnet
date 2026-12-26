using System.Collections.Generic;
using System.Linq;
using Proptastic.Report;

namespace Proptastic.Stateful;

/// <summary>
/// What steps run on threads did, in the order they did it, as a failure shows it (decisions 39,
/// 109 and 111): the steps taken first, numbered, then a column for each thread, its steps
/// numbered, time going down, and under each step what it did and how it ended. With it, what keys
/// the bug.
/// </summary>
/// <param name="Events">What the threads did, in order.</param>
/// <param name="First">The steps taken first, in order.</param>
/// <param name="Threads">Each thread's steps, as its pin replays them.</param>
/// <param name="Key">What keys the bug: <c>stuck</c>, <c>no order</c>, <c>invariant &lt;name&gt;</c>; none for a step's own failure.</param>
internal sealed record Interleaving(IReadOnlyList<Move> Events, IReadOnlyList<Said> First, IReadOnlyList<IReadOnlyList<Said>> Threads, string? Key)
{
    /// <summary>Between one column and the next.</summary>
    private const string Gap = "   ";

    /// <summary>A detail, as where a thread paused, under its step's text.</summary>
    private const string Detailed = "     ";

    /// <summary>How a step ended, under its step's text.</summary>
    private const string Answered = "   ";

    /// <summary><c>first</c> and the steps taken first, numbered, when there are any; then the threads' columns, unless no thread started a step. <paramref name="raw"/>, as an event lists it.</summary>
    internal string Text(bool raw)
    {
        var lines = new List<string>();
        if (First.Count > 0)
        {
            lines.Add("first");
            lines.AddRange(First.Select((said, place) => $"{place + 1}. {said.Text(raw)}"));
            if (Events.Count == 0)
            {
                return string.Join("\n", lines);
            }
        }
        var cells = Cells(raw);
        var columns = Events.Select(move => move.Thread + 1).Prepend(Threads.Count).Max();
        var widths = Enumerable.Range(0, columns).Select(thread => Header(thread, Threads.Count).Length).ToArray();
        foreach (var (thread, cell) in cells)
        {
            widths[thread] = System.Math.Max(widths[thread], Width(cell));
        }
        lines.Add(Headers(widths));
        lines.AddRange(cells.Select(cell => new string(' ', widths.Take(cell.Thread).Sum(width => width + Gap.Length)) + cell.Text));
        return string.Join("\n", lines);
    }

    /// <summary>Each event as its column shows it, after its thread, the locks in as few lines as say them.</summary>
    private List<(int Thread, string Text)> Cells(bool raw) =>
        [.. Compacted(Events).Select(move => move switch
        {
            Move.Started started => (started.Thread, $"{started.Number}. {Threads[started.Thread][started.Number - 1].Text(raw)}"),
            Move.Detail detail => (detail.Thread, Detailed + detail.Text),
            Move.Ended ended => (ended.Thread, Answered + "→ " + ended.Text),
            Move.Held held => (held.Thread, Detailed + held.Verb + " " + held.Lock),
            _ => (move.Thread, ""),
        })];

    /// <summary>How wide <paramref name="text"/> is, in code points.</summary>
    internal static int Width(string text) => text.EnumerateRunes().Count();

    /// <summary>The pin, <c>.Example(First(…), Thread(…), Thread(…))</c>, the <c>First</c> only when steps went first, to <paramref name="width"/>; none when a step's arguments have no source form.</summary>
    internal string? Pin(int width)
    {
        var sources = Said.Sources(All);
        if (sources.Any(source => source is null))
        {
            return null;
        }
        var first = sources.Take(First.Count).Select(source => source!).ToList();
        var threads = new List<IReadOnlyList<Spelled>>();
        var at = First.Count;
        foreach (var steps in Threads)
        {
            threads.Add([.. sources.Skip(at).Take(steps.Count).Select(source => source!)]);
            at += steps.Count;
        }
        if (Dialect.Current?.Parts(first, threads) is { } spoken)
        {
            return spoken.Rendered(0, 0, width);
        }
        var parts = threads.Select(thread => (Spelled)new Items("Thread(", [.. thread], ")")).ToList();
        if (first.Count > 0)
        {
            parts.Insert(0, new Items("First(", [.. first], ")"));
        }
        return new Items(".Example(", parts, ")").Rendered(0, 0, width);
    }

    /// <summary>Every step it shows, first and on each thread.</summary>
    internal IEnumerable<Said> All => First.Concat(Threads.SelectMany(steps => steps));

    /// <summary><c>thread 1</c>: the header over the column of the thread at <paramref name="thread"/>, from 0; past the <paramref name="steps"/> threads that take steps, one they spawned, <c>spawned 1</c>.</summary>
    internal static string Header(int thread, int steps) => thread < steps ? $"thread {thread + 1}" : $"spawned {thread - steps + 1}";

    /// <summary>Each thread's header over its column, as wide as <paramref name="widths"/> says.</summary>
    private string Headers(int[] widths) =>
        string.Concat(widths.Select((width, thread) => thread + 1 < widths.Length ? Header(thread, Threads.Count).PadRight(width) + Gap : Header(thread, Threads.Count)));

    /// <summary>
    /// The locks in an interleaving, as few lines as say them (decision 111): a lock taken and let
    /// go by a thread with nothing between is one line, <c>locks and unlocks "account"</c>; and
    /// where the schedule named one lock in all, a column names it the first time, then says
    /// <c>locks</c>, <c>unlocks</c>, as it can only be that one.
    /// </summary>
    internal static List<Move> Compacted(IReadOnlyList<Move> events)
    {
        var oneLock = events.OfType<Move.Held>().Select(held => held.Lock).Distinct().Count() == 1;
        var named = new HashSet<(int, string)>();
        var kept = new List<Move>();
        for (var index = 0; index < events.Count; index++)
        {
            if (events[index] is not Move.Held held)
            {
                kept.Add(events[index]);
                continue;
            }
            var verb = held.Verb;
            if (verb == "locks" && index + 1 < events.Count && events[index + 1] == new Move.Held(held.Thread, "unlocks", held.Lock))
            {
                verb = "locks and unlocks";
                index++;
            }
            var first = named.Add((held.Thread, held.Lock));
            kept.Add(oneLock && !first ? new Move.Detail(held.Thread, verb) : held with { Verb = verb });
        }
        return kept;
    }
}
