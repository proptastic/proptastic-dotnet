using System;
using System.Collections.Concurrent;
using System.IO;
using System.Threading;

namespace Proptastic.Files;

/// <summary>
/// Turns at writing a file that test processes running at once share, as the manifest: a lock on
/// a file beside it, held open with no sharing, which every process and thread takes before it
/// reads and writes. A thread of this process waits on the others first, so only one of them
/// waits on the file.
/// </summary>
internal static class Turns
{
    /// <summary>How long to wait for a turn before giving up on the write: a file is a convenience, never a reason to hang a test.</summary>
    private static readonly TimeSpan Longest = TimeSpan.FromSeconds(30);

    private static readonly ConcurrentDictionary<string, SemaphoreSlim> Here = new(StringComparer.Ordinal);

    /// <summary>Runs <paramref name="work"/> while holding <paramref name="lockFile"/>; an <see cref="IOException"/> if no turn came.</summary>
    internal static void Taking(string lockFile, Action work)
    {
        var mine = Here.GetOrAdd(Path.GetFullPath(lockFile), _ => new SemaphoreSlim(1, 1));
        if (!mine.Wait(Longest))
        {
            throw new IOException($"no turn at {lockFile} within {Longest.TotalSeconds} seconds");
        }
        try
        {
            using var held = Hold(lockFile);
            work();
        }
        finally
        {
            mine.Release();
        }
    }

    private static FileStream Hold(string lockFile)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(lockFile) ?? ".");
        var until = DateTime.UtcNow + Longest;
        while (true)
        {
            try
            {
                return new FileStream(lockFile, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException) when (DateTime.UtcNow < until)
            {
                Thread.Sleep(10);
            }
        }
    }
}
