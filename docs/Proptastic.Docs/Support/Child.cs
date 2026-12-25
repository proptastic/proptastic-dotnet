// The docs' test project started again by `dotnet test`, as a reader starts theirs, to run one
// property that fails on purpose: so the rerun line it prints names `dotnet test`, as a reader's
// does, and the failure reads as theirs.
using System.Diagnostics;

namespace Proptastic.Docs.Support;

/// <summary>Runs one test of the docs' project alone, in a process of its own.</summary>
internal static class Child
{
    /// <summary>
    /// The variables that would change what a property prints, beyond its settings: the width and
    /// the colour, as a terminal sets them.
    /// </summary>
    private static readonly string[] Unset = ["COLUMNS", "NO_COLOR", "FORCE_COLOR", "TERM"];

    /// <summary>
    /// The language <c>dotnet test</c> prints its own lines in, whatever the culture or UI language
    /// it would inherit: a capture finds the failure by those lines, which the .NET CLI translates.
    /// It's set last, so no property's variables can change it.
    /// </summary>
    private const string English = "en";

    /// <summary>
    /// What <paramref name="property"/>'s test printed, its output and error as one; and
    /// <paramref name="left"/>, where given, is shown the proptastic folder it ran in before it goes.
    /// </summary>
    internal static string Run(Failing property, Action<string>? left = null) => Run(property, left, detailed: false);

    /// <summary>
    /// What <paramref name="property"/>'s test printed, as <see cref="Run(Failing, Action{string}?)"/>,
    /// with <c>--output detailed</c> where <paramref name="detailed"/>, so a pass shows its output.
    /// </summary>
    internal static string Run(Failing property, Action<string>? left, bool detailed)
    {
        var folder = Directory.CreateTempSubdirectory("proptastic-docs-");
        try
        {
            var started = Started(property, folder.FullName);
            if (detailed)
            {
                started.ArgumentList.Add("--output");
                started.ArgumentList.Add("detailed");
            }
            using var process = Process.Start(started)!;
            var said = process.StandardOutput.ReadToEndAsync();
            var told = process.StandardError.ReadToEnd();
            process.WaitForExit();
            left?.Invoke(folder.FullName);
            return said.Result + told;
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    /// <summary>
    /// <c>dotnet test</c> on <paramref name="property"/>'s project, as built, picking <paramref name="property"/>'s test, in a
    /// fresh proptastic folder so nothing saved replays.
    /// </summary>
    private static ProcessStartInfo Started(Failing property, string folder)
    {
        var project = Path.Combine(DocsFolder.Root, property.Project);
        var started = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = project,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var argument in (string[])["test", "--no-build", "--configuration", Configuration(), "--no-ansi", "--no-progress",
            "--filter-method", property.Test])
        {
            started.ArgumentList.Add(argument);
        }
        foreach (var name in Unset)
        {
            started.Environment.Remove(name);
        }
        started.Environment["PROPTASTIC_DOCS_FAILING"] = "1";
        started.Environment["PROPTASTIC_SEED"] = property.Seed;
        started.Environment["PROPTASTIC_DIR"] = folder;
        started.Environment["PROPTASTIC_CORPUS"] = "off";
        foreach (var (name, value) in property.Under)
        {
            started.Environment[name] = value;
        }
        started.Environment["DOTNET_CLI_UI_LANGUAGE"] = English;
        return started;
    }

    /// <summary>The configuration this run was built in, <c>Debug</c> or <c>Release</c>, from where it runs.</summary>
    private static string Configuration() =>
        new DirectoryInfo(AppContext.BaseDirectory).Parent!.Name;
}
