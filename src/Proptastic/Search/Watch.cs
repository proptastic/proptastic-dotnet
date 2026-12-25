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
/// names nothing, and is taken again at the next look. An input that hangs draws no more.
/// </summary>
internal sealed class Watch(string folder, TimeSpan limit, Func<TimeSpan> clock, Action<int> exit)
{
    /// <summary>The status a hang ends the process with.</summary>
    internal const int Hung = 3;

    /// <summary>How long an input may run unless <c>PROPTASTIC_FUZZ_INPUT_LIMIT</c> says.</summary>
    internal static readonly TimeSpan Limit = TimeSpan.FromMilliseconds(1000);

    /// <summary>The input running, and since when; null between inputs.</summary>
    private volatile Running? running;

    /// <summary>The input whose choices <paramref name="copy"/> gives runs from now.</summary>
    internal void Started(Func<string> copy) => running = new Running(copy, clock());

    /// <summary>No input runs.</summary>
    internal void Ended() => running = null;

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
        Write(choices);
        exit(Hung);
        return true;
    }

    /// <summary>
    /// A watch on the process's own search: a background thread that looks ten times a limit, at
    /// most every 10ms, and ends the process with <see cref="Environment.Exit"/>.
    /// </summary>
    internal static Watch Watching(string folder, TimeSpan limit)
    {
        var started = Stopwatch.StartNew();
        var watch = new Watch(folder, limit, () => started.Elapsed, Environment.Exit);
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
        if (running is not { } input || clock() - input.Since <= limit)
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

    /// <summary>Writes <paramref name="choices"/> as <c>fuzz/hang-&lt;hash&gt;</c>; one that can't be written is said on stderr, as the hang still ends the process.</summary>
    private void Write(string choices)
    {
        var file = Path.Combine(folder, "fuzz", "hang-" + FileNames.Hex(choices, 4));
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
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

    private sealed record Running(Func<string> Copy, TimeSpan Since);
}
