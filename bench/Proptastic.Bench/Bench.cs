using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Proptastic.Bench;

/// <summary>
/// How long the library takes to run a property: the scenarios every edition of proptastic times
/// under the same names, each run in a process of its own. <c>just bench</c> runs it.
/// </summary>
/// <remarks>
/// <c>first</c> is a process's first check, as a test run alone pays it, compiling included;
/// <c>after</c> is the median of the checks after it. Both are at each property's own number of
/// tries, or at <c>PROPTASTIC_TRIES</c>.
/// </remarks>
public static class Bench
{
    // The fewest checks timed after the first, however long one takes.
    private const int Fewest = 5;

    // How long a scenario is timed for, once its first check has run.
    private static readonly TimeSpan Timed = TimeSpan.FromSeconds(1);

    /// <summary>Times the scenarios <paramref name="asked"/> names, every one of them if none is,
    /// the slow ones only with <c>--slow</c>.</summary>
    public static int Run(IReadOnlyList<Scenario> scenarios, string[] asked)
    {
        ArgumentNullException.ThrowIfNull(scenarios);
        ArgumentNullException.ThrowIfNull(asked);
        if (asked is ["--one", var one])
        {
            Time(scenarios.Single(scenario => scenario.Name == one));
            return 0;
        }

        var slow = asked.Contains("--slow");
        var names = asked.Where(word => word != "--slow").ToList();
        Console.WriteLine($"{"scenario",-16} {"first ms",12} {"after ms",12}");
        return scenarios
            .Where(scenario => slow || !scenario.Slow)
            .Where(scenario => names.Count == 0 || names.Exists(scenario.Name.Contains))
            .All(scenario => Alone(scenario.Name))
            ? 0
            : 1;
    }

    // Times a scenario in a process of its own, whose files go to a directory of its own.
    private static bool Alone(string name)
    {
        var files = Directory.CreateTempSubdirectory("proptastic-bench");
        var bench = Environment.ProcessPath
            ?? throw new InvalidOperationException("this process's own path isn't known");
        var start = new ProcessStartInfo(bench, ["--one", name]);
        start.Environment["PROPTASTIC_DIR"] = files.FullName;
        start.Environment["PROPTASTIC_CORPUS"] = Path.Combine(files.FullName, "corpus");
        using var process = Process.Start(start)
            ?? throw new InvalidOperationException($"{name} couldn't be started");
        process.WaitForExit();
        files.Delete(recursive: true);
        return process.ExitCode == 0;
    }

    // Prints a scenario's line, timed here; what the properties print is dropped.
    private static void Time(Scenario scenario)
    {
        var printing = Console.Out;
        Console.SetOut(TextWriter.Null);
        var first = Once(scenario);
        var started = Stopwatch.StartNew();
        var after = new List<double>();
        while (!scenario.Slow && (after.Count < Fewest || started.Elapsed < Timed))
        {
            after.Add(Once(scenario));
        }

        after.Sort();
        var median = after.Count == 0 ? first : after[after.Count / 2];
        printing.WriteLine(string.Create(
            CultureInfo.InvariantCulture, $"{scenario.Name,-16} {first,12:F3} {median,12:F3}"));
    }

    // How many milliseconds one check takes, which must end as the scenario says: a benchmark of
    // a property that stopped failing, or started to, times something else. What it saved is
    // deleted after, so the next check finds the failure again rather than replaying it.
    private static double Once(Scenario scenario)
    {
        var started = Stopwatch.GetTimestamp();
        var failed = Failed(scenario.Check);
        var took = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        if (failed != scenario.Fails)
        {
            throw new InvalidOperationException($"{scenario.Name} didn't end as it should");
        }

        var files = Environment.GetEnvironmentVariable("PROPTASTIC_DIR");
        var saved = Path.Combine(files ?? ".proptastic", "counterexamples");
        if (files is not null && Directory.Exists(saved))
        {
            Directory.Delete(saved, recursive: true);
        }

        return took;
    }

    private static bool Failed(Action check)
    {
        try
        {
            check();
            return false;
        }
        catch (PropertyFailedException)
        {
            return true;
        }
    }
}
