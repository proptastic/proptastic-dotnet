using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Proptastic.Files;

namespace Proptastic.Search;

/// <summary>
/// Watches the input a search runs, from a thread of its own, and ends the process with 3 once one
/// runs past its limit, its choices written first to <c>fuzz/hang-&lt;hash&gt;</c> under
/// proptastic's folder, in the corpus's text form, the hash its SHA-256's first 4 bytes, so it can
/// be run again (decision 70). It looks only while the check runs an input, never between inputs
/// or while a find is shrunk, and never while a debugger is attached, as a breakpoint stops an
/// input as a hang does. It looks at the clock first and copies the choices only once the input
/// is past its limit: the search may still be drawing as they're copied, so a copy that tears
/// names nothing, and is taken again at the next look. An input that hangs draws no more. What
/// has a deadline of its own isn't timed, as it fails as stuck, which says more than a hang:
/// a schedule of steps on threads (<see cref="Untimed"/>). An input running as the process ends
/// otherwise, as an exception no one caught on a thread of its own ends it, is written to
/// <c>fuzz/crash-&lt;hash&gt;</c> (<see cref="Crashed"/>).
/// </summary>
internal sealed class Watch(string folder, TimeSpan limit, Func<TimeSpan> clock, Action<int> exit)
{
    /// <summary>The status a hang ends the process with.</summary>
    internal const int Hung = 3;

    /// <summary>How long an input may run unless <c>PROPTASTIC_FUZZ_INPUT_LIMIT</c> says.</summary>
    internal static readonly TimeSpan Limit = TimeSpan.FromMilliseconds(1000);

    /// <summary>The watch on the process's own search, once one is armed.</summary>
    private static volatile Watch? current;

    /// <summary>Held while the running input or its timing changes, as the watch reads both at once.</summary>
    private readonly ThreadingLock changing = new();

    /// <summary>Whether an input hung, so the process's end names no crash.</summary>
    private bool hung;

    /// <summary>The input running, and since when it's timed, null while it isn't; null between inputs.</summary>
    private Running? running;

    /// <summary>The input whose choices <paramref name="copy"/> gives runs from now, timed.</summary>
    internal void Started(Func<string> copy)
    {
        lock (changing)
        {
            running = new Running(copy, clock());
        }
    }

    /// <summary>No input runs.</summary>
    internal void Ended()
    {
        lock (changing)
        {
            running = null;
        }
    }

    /// <summary>
    /// Until disposed, the running input isn't timed, as what runs has a deadline of its own; then
    /// it's timed from then on. One that wasn't timed before, as nothing a search doesn't run is,
    /// isn't timed after.
    /// </summary>
    internal IDisposable Untimed() => Timed(false) ? new Restore(() => Timed(true)) : Restore.Nothing;

    /// <summary>The process's own search's input untimed until disposed, as <see cref="Untimed()"/>; nothing where no search is watched.</summary>
    internal static IDisposable OwnDeadline() => current is { } watch ? watch.Untimed() : Restore.Nothing;

    /// <summary>Times the running input from now, or not until told to again: whether it was timed.</summary>
    private bool Timed(bool timed)
    {
        lock (changing)
        {
            if (running is not { } input)
            {
                return false;
            }
            running = input with { Since = timed ? clock() : null };
            return input.Since is not null;
        }
    }

    /// <summary>
    /// One look: where the running input is past its limit and its choices copy whole, writes them
    /// and ends the process; whether it did.
    /// </summary>
    internal bool Look()
    {
        if (Overdue() is not { } choices)
        {
            return false;
        }
        lock (changing)
        {
            hung = true;
        }
        Write("hang", choices);
        exit(Hung);
        return true;
    }

    /// <summary>
    /// Where the process ends while an input runs, other than by a hang: writes the input's
    /// choices to <c>fuzz/crash-&lt;hash&gt;</c>, as decision 70's worker does; whether it did.
    /// What .NET ends with no handler run, as a stack overflow, it can't name.
    /// </summary>
    internal bool Crashed()
    {
        Running? input;
        lock (changing)
        {
            input = hung ? null : running;
        }
        return input is not null && WroteCrash(input);
    }

    /// <summary>
    /// Writes <paramref name="input"/>'s choices to <c>fuzz/crash-&lt;hash&gt;</c>, trying three
    /// times, as the input's thread may still be drawing while it's copied: whether it did.
    /// </summary>
    private bool WroteCrash(Running input)
    {
        for (var copy = 0; copy < 3; copy++)
        {
            try
            {
                Write("crash", input.Copy());
                return true;
            }
            catch (InvalidOperationException)
            {
            }
            catch (ArgumentException)
            {
            }
        }
        return false;
    }

    /// <summary>
    /// A watch on the process's own search: a background thread that looks ten times a limit, at
    /// most every 10ms, and ends the process with <see cref="Environment.Exit"/>.
    /// </summary>
    internal static Watch Watching(string folder, TimeSpan limit)
    {
        var started = Stopwatch.StartNew();
        var watch = new Watch(folder, limit, () => started.Elapsed, Environment.Exit);
        current = watch;
        AppDomain.CurrentDomain.UnhandledException += (_, _) => watch.Crashed();
        AppDomain.CurrentDomain.ProcessExit += (_, _) => watch.Crashed();
        var every = TimeSpan.FromTicks(Math.Max(TimeSpan.FromMilliseconds(10).Ticks, limit.Ticks / 10));
        var thread = new Thread(() => watch.Looking(every)) { IsBackground = true, Name = "proptastic watch" };
        thread.Start();
        return watch;
    }

    private void Looking(TimeSpan every)
    {
        while (true)
        {
            Thread.Sleep(every);
            if (!Debugger.IsAttached && Look())
            {
                return;
            }
        }
    }

    /// <summary>The running input's choices, where it's past its limit and they copy whole; else null.</summary>
    private string? Overdue()
    {
        Running? input;
        lock (changing)
        {
            input = running;
        }
        if (input?.Since is not { } since || clock() - since <= limit)
        {
            return null;
        }
        try
        {
            return input.Copy();
        }
        catch (InvalidOperationException)
        {
            return null;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    /// <summary>Writes <paramref name="choices"/> as <c>fuzz/&lt;kind&gt;-&lt;hash&gt;</c>; one that can't be written is said on stderr, as the hang still ends the process.</summary>
    private void Write(string kind, string choices)
    {
        var fuzz = Path.Combine(folder, "fuzz");
        var file = Path.Combine(fuzz, kind + "-" + FileNames.Hex(choices, 4));
        try
        {
            Directory.CreateDirectory(fuzz);
            File.WriteAllText(file, choices + "\n");
        }
        catch (IOException failed)
        {
            Console.Error.WriteLine($"proptastic: couldn't write {file}: {failed.Message}");
        }
        catch (UnauthorizedAccessException failed)
        {
            Console.Error.WriteLine($"proptastic: couldn't write {file}: {failed.Message}");
        }
    }

    private sealed record Running(Func<string> Copy, TimeSpan? Since);

    private sealed class Restore(Action? restore) : IDisposable
    {
        internal static readonly Restore Nothing = new(null);

        public void Dispose() => restore?.Invoke();
    }
}
