using System;
using System.IO;
using System.Text;
using System.Threading;

namespace Proptastic.Files;

/// <summary>
/// How the library writes a file a reader may be reading: whole, through a temporary file renamed
/// over it, so no reader, in this process or another, sees half of one.
/// </summary>
internal static class Writing
{
    private static long writes;

    /// <summary>
    /// Writes <paramref name="text"/> as UTF-8 without a byte order mark, each line ended by a line
    /// feed as given, over <paramref name="file"/>, making its folder as needed.
    /// </summary>
    internal static void Replace(string file, string text)
    {
        var folder = Path.GetDirectoryName(file) ?? ".";
        Directory.CreateDirectory(folder);
        var temporary = Path.Combine(folder, TemporaryName(file));
        try
        {
            File.WriteAllText(temporary, text, new UTF8Encoding(false));
            File.Move(temporary, file, overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    /// <summary>The text of <paramref name="file"/>, or null where there's none.</summary>
    internal static string? ReadIfThere(string file)
    {
        try
        {
            return File.ReadAllText(file, Encoding.UTF8);
        }
        catch (Exception missing) when (missing is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    /// <summary>A name no other writer, in this process or another, gives its temporary file at once.</summary>
    private static string TemporaryName(string file) =>
        $".{Path.GetFileName(file)}.{Environment.ProcessId}.{Interlocked.Increment(ref writes)}.tmp";
}
