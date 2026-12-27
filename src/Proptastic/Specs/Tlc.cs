using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace Proptastic.Specs;

/// <summary>Why TLC couldn't say.</summary>
internal sealed class TlcFailure(string reason) : Exception(reason);

/// <summary>
/// TLC, run once, as a process of its own (the <c>tlc</c> binding, E18): <c>java -cp
/// &lt;PROPTASTIC_TLC&gt; tlc2.TLC</c>, <c>java</c> from <c>JAVA_HOME</c>, else the <c>PATH</c>, on
/// modules proptastic wrote into a folder of their own that extend a spec in a library folder.
/// One worker, so the same modules print the same, and the folder is deleted after.
/// </summary>
internal sealed record Tlc(string Jar, string Java)
{
    /// <summary>TLC at <paramref name="jar"/>, run by <c>JAVA_HOME</c>'s <c>java</c>, else the one on the <c>PATH</c>.</summary>
    internal static Tlc At(string jar) => new(jar, JavaOf(Running.Settings.Said("JAVA_HOME")));

    private static string JavaOf(string? home)
    {
        var java = OperatingSystem.IsWindows() ? "java.exe" : "java";
        if (!string.IsNullOrWhiteSpace(home))
        {
            return Path.Combine(home, "bin", java);
        }
        var folders = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);
        return folders.Select(folder => Path.Combine(folder, java)).FirstOrDefault(File.Exists) ?? java;
    }

    /// <summary>A module to write, by its name, and its text.</summary>
    internal sealed record Written(string Name, string Text);

    /// <summary>
    /// What TLC printed checking <paramref name="module"/>, of <paramref name="modules"/> written
    /// with <paramref name="config"/>, finding the spec in <paramref name="run"/>'s library; it throws a
    /// <see cref="TlcFailure"/> where it couldn't start, or printed nothing within its limit.
    /// </summary>
    internal string Run(string module, IReadOnlyList<Written> modules, string config, (string Library, TimeSpan Limit) run)
    {
        var work = Directory.CreateTempSubdirectory("proptastic-tlc-").FullName;
        try
        {
            foreach (var written in modules)
            {
                File.WriteAllText(Path.Combine(work, written.Name + ".tla"), written.Text);
            }
            File.WriteAllText(Path.Combine(work, module + ".cfg"), config);
            string[] arguments =
            [
                "-XX:+UseParallelGC", "-Djava.io.tmpdir=" + work, "-DTLA-Library=" + run.Library, "-cp", Jar, "tlc2.TLC", "-deadlock", "-workers", "1",
                "-metadir", Path.Combine(work, "states"), "-config", module + ".cfg", module,
            ];
            return Printed(arguments, work, run.Limit);
        }
        finally
        {
            Directory.Delete(work, recursive: true);
        }
    }

    private string Printed(string[] arguments, string work, TimeSpan limit) => Ran(Java, arguments, work, limit).Output;

    /// <summary>
    /// How <paramref name="program"/> ended, run with <paramref name="arguments"/> in
    /// <paramref name="folder"/>, and what it printed, its errors after its output; it throws a
    /// <see cref="TlcFailure"/> where it couldn't start, or didn't end in <paramref name="limit"/>.
    /// </summary>
    internal static (int Code, string Output) Ran(string program, IEnumerable<string> arguments, string folder, TimeSpan limit)
    {
        using var process = Started(program, arguments, folder);
        var output = process.StandardOutput.ReadToEndAsync();
        var errors = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(limit))
        {
            process.Kill(entireProcessTree: true);
            throw new TlcFailure($"nothing in {(int)limit.TotalSeconds}s");
        }
        return (process.ExitCode, output.GetAwaiter().GetResult() + errors.GetAwaiter().GetResult());
    }

    /// <summary><paramref name="program"/> started with <paramref name="arguments"/> in <paramref name="folder"/>, its output and errors read here; it throws a <see cref="TlcFailure"/> where it couldn't start.</summary>
    private static Process Started(string program, IEnumerable<string> arguments, string folder)
    {
        var start = new ProcessStartInfo(program) { WorkingDirectory = folder, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }
        try
        {
            return Process.Start(start) ?? throw new TlcFailure($"couldn't start {program}");
        }
        catch (Win32Exception unstarted)
        {
            throw new TlcFailure($"couldn't start {program}: {unstarted.Message}");
        }
    }

    /// <summary>TLC's first word on what went wrong, or <paramref name="otherwise"/>: for a module that doesn't parse, the first error the parser gave.</summary>
    internal static string Error(string output, string otherwise)
    {
        var lines = output.Split('\n').Select(line => line.Trim()).ToList();
        var errors = lines.FindIndex(line => line.StartsWith("*** Errors:", StringComparison.Ordinal));
        if (errors >= 0)
        {
            return string.Join(": ", lines.Skip(errors + 1).Where(line => line.Length > 0).Take(2));
        }
        return lines.FirstOrDefault(line => line.StartsWith("Error", StringComparison.Ordinal) || line.StartsWith("Unknown", StringComparison.Ordinal)
            || line.StartsWith("Attempted", StringComparison.Ordinal)) ?? otherwise;
    }
}
