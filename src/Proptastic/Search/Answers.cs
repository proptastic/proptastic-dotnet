using System;
using System.IO;
using System.Text;
using System.Threading;

namespace Proptastic.Search;

/// <summary>
/// Where a search's answers go, and whether it's been told to stop: protocol 1's answers to
/// <c>fuzz</c>, one line each, its fields separated by tabs, as every edition's test process
/// gives them.
/// </summary>
internal interface IAnswers
{
    /// <summary>One answer: its fields, a tab between each.</summary>
    void Say(params string[] fields);

    /// <summary>Whether the search has been told to stop.</summary>
    bool Stopping { get; }
}

/// <summary>
/// The process's own stdout, and a <c>STOP</c> line on its stdin: written straight to the
/// stream, the answers are never captured with a test's output, whatever its framework does to
/// <see cref="Console.Out"/>. The input is read on a thread of its own, which never keeps the
/// process from ending.
/// </summary>
internal sealed class Stdio : IAnswers
{
    private readonly Stream output = Console.OpenStandardOutput();
    private readonly ThreadingLock writing = new();
    private bool said;
    private volatile bool stopped;

    internal Stdio()
    {
        var reading = new Thread(() => stopped = Told(Console.OpenStandardInput())) { IsBackground = true, Name = "proptastic STOP" };
        reading.Start();
    }

    public bool Stopping => stopped;

    public void Say(params string[] fields)
    {
        lock (writing)
        {
            // A first answer starts on a line of its own, whatever the test's output left unended.
            var line = (said ? "" : "\n") + string.Join('\t', fields) + "\n";
            said = true;
            output.Write(Encoding.UTF8.GetBytes(line));
            output.Flush();
        }
    }

    /// <summary>Whether <paramref name="input"/> says <c>STOP</c> on a line before it ends.</summary>
    internal static bool Told(Stream input)
    {
        using var reader = new StreamReader(input);
        while (reader.ReadLine() is { } line)
        {
            if (line.Trim() == "STOP")
            {
                return true;
            }
        }
        return false;
    }
}
