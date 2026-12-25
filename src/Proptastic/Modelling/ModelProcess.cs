using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace Proptastic.Modelling;

/// <summary>A model's own process: its standard input and output, a line at a time. Its standard error is the test's, so what a model says there is seen.</summary>
internal sealed class ModelProcess : IModelLines
{
    private readonly Process process;

    /// <summary>The model as it was started: its program and arguments.</summary>
    private readonly string command;

    /// <summary>How long a model may take to end once its input has, before it's killed.</summary>
    internal TimeSpan Limit { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary><paramref name="executable"/>, a file, started with <paramref name="arguments"/> in <paramref name="folder"/>; it throws where it couldn't be.</summary>
    internal ModelProcess(string executable, string[] arguments, string folder)
    {
        command = string.Join(' ', [executable, .. arguments]);
        var start = new ProcessStartInfo(executable)
        {
            WorkingDirectory = folder,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
            StandardInputEncoding = new UTF8Encoding(false),
            StandardOutputEncoding = new UTF8Encoding(false),
        };
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }
        process = Process.Start(start) ?? throw new InvalidOperationException("no process started");
        process.StandardInput.NewLine = "\n";
        process.StandardInput.AutoFlush = true;
    }

    public void Send(string line)
    {
        try
        {
            process.StandardInput.WriteLine(line);
        }
        catch (IOException broken)
        {
            throw new ModelFailure(broken.Message);
        }
    }

    // ReadLine takes a return before the break with it, as the protocol's lines may end either way.
    public string? Receive() => process.StandardOutput.ReadLine();

    /// <summary>
    /// Ends the model's input, so a model reading its lines to the end stops, and waits for it to
    /// end, <see cref="Limit"/> at most: past that, it's killed with what it started, and what's
    /// returned says so.
    /// </summary>
    public string? Close()
    {
        try
        {
            process.StandardInput.Close();
        }
        catch (IOException)
        {
            // it stopped already, which is what closing it asks
        }
        using (process)
        {
            if (process.WaitForExit(Limit))
            {
                return null;
            }
            process.Kill(entireProcessTree: true);
            return $"proptastic: the model {command} didn't end within {Running.Run.Counted((int)Limit.TotalSeconds, "second", "seconds")} of being stopped, so it was killed";
        }
    }
}

/// <summary>Where a model's program is, and the model started.</summary>
internal static class Starting
{
    /// <summary>
    /// <paramref name="model"/> started in the test project's folder <paramref name="root"/>,
    /// <paramref name="models"/> being where a model named without a path is: its first line read.
    /// It throws a <see cref="ModelFailure"/> where it couldn't be, ending in how to build it.
    /// </summary>
    internal static ModelSession Started(Model model, string root, string models) => model.Started switch
    {
        Program.Command command => new ModelSession("command", Spawned(command.Executable, [.. command.Arguments], root, null)),
        Program.Lean lean => StartedLean(lean, root, models),
        _ => throw new InvalidOperationException(model.ToString()),
    };

    private static ModelSession StartedLean(Program.Lean lean, string root, string models)
    {
        var place = Path.GetFullPath(lean.Project is { } project ? Path.Combine(root, project) : Path.Combine(models, "lean"));
        var program = Path.Combine(place, ".lake", "build", "bin", lean.Executable + (OperatingSystem.IsWindows() ? ".exe" : ""));
        IModelLines lines;
        try
        {
            lines = Spawned(program, [], root, place);
        }
        catch (ModelFailure unstarted)
        {
            throw new ModelFailure(unstarted.Message, new UnstartedLean(lean.Name, program, place));
        }
        var session = new ModelSession("Lean", lines);
        session.Version ??= LakeVersion.Of(place);
        return session;
    }

    /// <summary><paramref name="executable"/> run with <paramref name="arguments"/> in <paramref name="root"/>, or why it couldn't be, saying how to build the Lake project <paramref name="building"/> when it's a Lean model's.</summary>
    private static ModelProcess Spawned(string executable, string[] arguments, string root, string? building)
    {
        try
        {
            return new ModelProcess(Found(executable, root), arguments, root);
        }
        catch (Exception unstarted) when (unstarted is ModelFailure or Win32Exception or InvalidOperationException or IOException)
        {
            var how = building is null ? "" : $": run `lake build` in {building}";
            var words = string.Join(' ', [executable, .. arguments]);
            throw new ModelFailure($"proptastic: couldn't start the model {words} ({unstarted.Message}){how}");
        }
    }

    /// <summary>The file <paramref name="executable"/> names: a path from <paramref name="root"/>, or, with no <c>/</c> in it, the first executable file of that name on the <c>PATH</c>.</summary>
    internal static string Found(string executable, string root)
    {
        if (executable.Contains('/', StringComparison.Ordinal) || executable.Contains('\\', StringComparison.Ordinal))
        {
            var file = Path.GetFullPath(Path.Combine(root, executable));
            return File.Exists(file) ? file : throw new ModelFailure("no such program");
        }
        return OnPath(executable) ?? throw new ModelFailure($"no {executable} on the PATH");
    }

    private static string? OnPath(string name)
    {
        var folders = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);
        string[] endings = OperatingSystem.IsWindows() ? ["", ".exe", ".cmd", ".bat"] : [""];
        return folders.SelectMany(folder => endings.Select(ending => Path.Combine(folder, name + ending))).FirstOrDefault(File.Exists);
    }
}
