using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Proptastic.Running;

namespace Proptastic.Stateful;

/// <summary>
/// Why the threads' answers fit no order of their steps, one at a time (decision 111): what each
/// thread saw, the orders tried and where each stopped fitting, the state the threads left when an
/// order ended otherwise, and which steps overlapped, so could have taken effect either way round.
/// </summary>
/// <example>
/// <code language="text">
/// no order of the threads' steps, one at a time, gives what they saw
///   they saw:       thread 1: withdraw(1) → true
///                   thread 2: withdraw(100) → true
///   one at a time:  withdraw(100) → true, then withdraw(1) → false
///                   withdraw(1) → true,   then withdraw(100) → false
///   thread 1's withdraw(1) → true began before thread 2's withdraw(100) and ended after it
/// </code>
/// </example>
internal static class NoOrder
{
    /// <summary>The most orders shown: past four, the ones that got furthest are where the threads' answers part from every order.</summary>
    private const int OrdersShown = 4;

    private const string TheySaw = "they saw:";
    private const string OneAtATime = "one at a time:";
    private const string ThreadsLeft = "the threads left:";
    private const string OnTheModel = "on the model:";
    private const string NoneOverlapped = "no two of the threads' steps overlapped";

    /// <summary>
    /// Why steps that ran one at a time on their threads fit no order (decision 219): taken again
    /// in that order, on a new state, they ended otherwise, so something they use outlives a run.
    /// </summary>
    private const string SharedState =
        NoneOverlapped + ", yet run again in that order they ended otherwise: they use something outside their state, "
        + "which every run shares, or a clock or a random number";

    /// <summary>
    /// Why a failure on the model is no race: the threads' answers fit an order of the steps on
    /// the code, and no order on the model gives them, so that order differs from the model with
    /// no thread but one.
    /// </summary>
    private const string NotARace = "not a race: one at a time, the code gives these answers too, and the model doesn't";

    /// <summary>
    /// When no order of the steps, one at a time, gives what the threads saw, why, and what keys
    /// it: the invariant when a step that ended as on its thread broke it one at a time, so
    /// shrinking may take away the steps after it that hid it from the end state; else <c>no order</c>.
    /// </summary>
    internal static (string Message, string Key)? Of<TState>(Linearizer<TState> linearizer)
    {
        if (linearizer.Check() is not { } closest)
        {
            return null;
        }
        var key = closest.Invariant is { } index ? "invariant " + linearizer.Invariant(index) : "no order";
        return (Said(linearizer, closest, Settings.Width()), key);
    }

    /// <summary>
    /// The failure's lines, no wider than <paramref name="width"/> where they can break, the step
    /// that stopped fitting first <paramref name="closest"/>'s.
    /// </summary>
    internal static string Said<TState>(Linearizer<TState> linearizer, Closest closest, int width)
    {
        var orders = linearizer.Tried;
        var shown = Furthest(orders);
        var ended = shown.Any(order => order.Ended);
        var key = (ended ? ThreadsLeft : OneAtATime).Length + 2;
        var left = ended && linearizer.Left is { } state ? Keyed(ThreadsLeft, [state], key) : [];
        var tried = Listed(shown, orders.Count, width - 2 - key);
        if (linearizer.IsOnModel)
        {
            return OnModel(linearizer, tried, key);
        }
        List<string> lines =
        [
            "no order of the threads' steps, one at a time, gives what they saw",
            .. Keyed(TheySaw, SawByThread(linearizer), key),
            .. Keyed(OneAtATime, tried, key),
            .. left,
            .. Overlapped(linearizer, closest, width),
        ];
        return string.Join("\n", lines);
    }

    /// <summary>What the threads saw and the orders tried on the model, <paramref name="tried"/>, lined up <paramref name="key"/> in, and why it's no race.</summary>
    private static string OnModel<TState>(Linearizer<TState> linearizer, List<string> tried, int key)
    {
        List<string> lines =
        [
            "no order of the steps, one at a time on the model, gives what they saw",
            .. Keyed(TheySaw, SawByThread(linearizer), key),
            .. Keyed(OnTheModel, tried, key),
            "  " + NotARace,
        ];
        return string.Join("\n", lines);
    }

    /// <summary><paramref name="values"/> under <paramref name="label"/>: the first beside it, the rest below, lined up <paramref name="key"/> in.</summary>
    private static IEnumerable<string> Keyed(string label, IReadOnlyList<string> values, int key) =>
        values.Select((value, index) => "  " + (index == 0 ? label : "").PadRight(key) + value);

    /// <summary><c>thread 1: withdraw(1) → true</c>: each thread's steps as they ended, in its order.</summary>
    private static List<string> SawByThread<TState>(Linearizer<TState> linearizer)
    {
        var calls = linearizer.Calls;
        return [.. calls.Select(call => call.Thread).Distinct().Order().Select(thread =>
            (thread == Call.First ? "first" : $"thread {thread + 1}") + ": "
            + string.Join(", ", Enumerable.Range(0, calls.Count).Where(index => calls[index].Thread == thread).Select(linearizer.Said)))];
    }

    /// <summary>The orders shown: those that got furthest first, as the search tried them among equals.</summary>
    private static List<OrderTried> Furthest(List<OrderTried> orders) =>
        [.. orders.Select((order, place) => (order, place)).OrderByDescending(pair => pair.order.Fitted.Count).ThenBy(pair => pair.place).Take(OrdersShown).Select(pair => pair.order)];

    /// <summary>A part of an order's line, and what goes before it: <c> then </c>, or nothing.</summary>
    private sealed record Piece(string Before, string Text);

    /// <summary>
    /// Each order shown on a line, its steps joined by <c>then</c> and lined up in columns, then how
    /// many more were tried, of <paramref name="tried"/>, when some aren't shown. When a line passes
    /// <paramref name="room"/>, none is lined up, and each breaks before a <c>then</c>.
    /// </summary>
    private static List<string> Listed(List<OrderTried> shown, int tried, int room)
    {
        var rows = shown.Select(Pieces).ToList();
        var lines = Aligned(rows);
        if (lines.Any(line => Interleaving.Width(line) > room))
        {
            lines = [.. rows.SelectMany(row => Broken(row, room))];
        }
        var more = tried - rows.Count;
        if (more > 0)
        {
            lines.Add($"{more.ToString("N0", CultureInfo.InvariantCulture)} more {(more == 1 ? "order" : "orders")} tried, none further");
        }
        return lines;
    }

    /// <summary>An order's parts: each step that fitted as it ended, then the step that didn't, or how the state ended when every step fitted.</summary>
    private static List<Piece> Pieces(OrderTried order)
    {
        static string Then(int index) => index == 0 ? "" : " then ";
        var fitted = order.Fitted.Select((said, index) => new Piece(Then(index), said + ",")).ToList();
        if (!order.Ended)
        {
            return [.. fitted, new Piece(Then(order.Fitted.Count), order.Stopped)];
        }
        var ends = "the state ends as " + order.Stopped;
        return [.. fitted, fitted.Count == 0 ? new Piece("", ends) : new Piece(" ", "and " + ends)];
    }

    /// <summary>Each row on a line, a part padded to the widest in its column of those with more after.</summary>
    private static List<string> Aligned(List<List<Piece>> rows)
    {
        var widths = new List<int>();
        foreach (var row in rows)
        {
            for (var column = 0; column < row.Count - 1; column++)
            {
                var width = Interleaving.Width(row[column].Text);
                if (column < widths.Count)
                {
                    widths[column] = Math.Max(widths[column], width);
                }
                else
                {
                    widths.Add(width);
                }
            }
        }
        return [.. rows.Select(row => string.Concat(row.Select((piece, column) =>
            piece.Before + piece.Text + new string(' ', column + 1 < row.Count ? widths[column] - Interleaving.Width(piece.Text) : 0))))];
    }

    /// <summary>A row broken into lines of at most <paramref name="room"/>, where it can be: before a part.</summary>
    private static List<string> Broken(List<Piece> row, int room)
    {
        var lines = new List<string>();
        var line = "";
        foreach (var piece in row)
        {
            if (line.Length > 0 && Interleaving.Width(line + piece.Before + piece.Text) > room)
            {
                lines.Add(line);
                var word = piece.Before.Trim();
                line = "  " + (word.Length == 0 ? "" : word + " ");
            }
            else
            {
                line += piece.Before;
            }
            line += piece.Text;
        }
        return [.. lines, line];
    }

    /// <summary>
    /// Which steps overlapped, as lines no wider than <paramref name="width"/>; or, when none did,
    /// that run again in that order they ended otherwise (decision 219), unless what stopped
    /// <paramref name="closest"/> was an invariant, which the threads check only once they're done.
    /// </summary>
    private static IEnumerable<string> Overlapped<TState>(Linearizer<TState> linearizer, Closest closest, int width)
    {
        if (Overlap(linearizer, closest.Call) is { } sentence)
        {
            return Wrapped(sentence, width);
        }
        return closest.Invariant is null ? Filled(SharedState, width) : ["  " + NoneOverlapped];
    }

    /// <summary>
    /// Which of a schedule's steps overlapped, so could have taken effect either way round: one
    /// that began before another and ended after it, else one that began first and ended while the
    /// other ran; <paramref name="focus"/> first, the step that stopped fitting first. Null when no
    /// two did.
    /// </summary>
    private static string? Overlap<TState>(Linearizer<TState> linearizer, int? focus)
    {
        var calls = linearizer.Calls;
        bool Around(int outer, int inner) => calls[outer].Start < calls[inner].Start && calls[inner].End < calls[outer].End;
        bool Across(int one, int other) => calls[one].Start < calls[other].Start && calls[other].Start < calls[one].End;
        var indices = Enumerable.Range(0, calls.Count).ToList();
        var pairs = (focus is { } at ? indices.Select(other => (at, other)) : []).Concat(indices.SelectMany(one => indices.Select(other => (one, other)))).ToList();
        if (FirstEither(pairs, Around) is { } around)
        {
            return Sentence(linearizer, around, "ended after it");
        }
        return FirstEither(pairs, Across) is { } across ? Sentence(linearizer, across, "ended while it ran") : null;
    }

    /// <summary>The first of <paramref name="pairs"/>, either way round, that <paramref name="test"/> holds of.</summary>
    private static (int, int)? FirstEither(List<(int, int)> pairs, Func<int, int, bool> test)
    {
        foreach (var (one, other) in pairs)
        {
            if (test(one, other))
            {
                return (one, other);
            }
            if (test(other, one))
            {
                return (other, one);
            }
        }
        return null;
    }

    /// <summary><c>thread 1's withdraw(1) → true began before thread 2's withdraw(100) and …</c>.</summary>
    private static string Sentence<TState>(Linearizer<TState> linearizer, (int First, int Second) pair, string how)
    {
        var calls = linearizer.Calls;
        string Numbered(int index, string shown) =>
            calls.Count(other => other.Thread == calls[index].Thread) == 1 ? shown : $"{shown} (step {calls[index].Number})";
        return $"thread {calls[pair.First].Thread + 1}'s {Numbered(pair.First, linearizer.Said(pair.First))} began before "
            + $"thread {calls[pair.Second].Thread + 1}'s {Numbered(pair.Second, linearizer.Shown(pair.Second))} and {how}";
    }

    /// <summary>
    /// <paramref name="text"/> two spaces in, on one line where it fits in <paramref name="width"/>,
    /// else after its colon, each part broken between words to lines no wider.
    /// </summary>
    private static List<string> Filled(string text, int width)
    {
        var colon = text.IndexOf(": ", StringComparison.Ordinal);
        return 2 + Interleaving.Width(text) <= width || colon < 0
            ? Words(text, width)
            : [.. Words(text[..(colon + 1)], width), .. Words(text[(colon + 2)..], width)];
    }

    /// <summary><paramref name="text"/> two spaces in, broken between words to lines no wider than <paramref name="width"/>.</summary>
    private static List<string> Words(string text, int width)
    {
        var lines = new List<string>();
        var line = "";
        foreach (var word in text.Split(' '))
        {
            if (line.Length > 0 && 2 + Interleaving.Width(line + " " + word) > width)
            {
                lines.Add("  " + line);
                line = "";
            }
            line = line.Length == 0 ? word : line + " " + word;
        }
        return [.. lines, "  " + line];
    }

    /// <summary><paramref name="sentence"/> two spaces in, broken before its last <c>and ended</c> when it's too wide.</summary>
    private static IEnumerable<string> Wrapped(string sentence, int width)
    {
        var and = sentence.LastIndexOf(" and ended ", StringComparison.Ordinal);
        return 2 + Interleaving.Width(sentence) <= width || and < 0 ? ["  " + sentence] : ["  " + sentence[..and], "  " + sentence[(and + 1)..]];
    }
}
