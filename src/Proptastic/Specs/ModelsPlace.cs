using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Proptastic.Files;
using Proptastic.Running;

namespace Proptastic.Specs;

/// <summary>Why the models couldn't be built or checked, and what was done before it, a line each.</summary>
internal sealed class ModelsFailure(string message) : Exception(message)
{
    internal IReadOnlyList<string> Said { get; init; } = [];
}

/// <summary>Where the models are, the folder files are named from, and the TLC that checks them.</summary>
internal sealed record ModelsPlace(string Folder, Tlc? Tlc, string? Root)
{
    /// <summary>How long TLC has to check one spec, and Lake to build.</summary>
    internal static readonly TimeSpan Limit = TimeSpan.FromSeconds(600);

    /// <summary>Where <c>PROPTASTIC_MODELS</c> says the models are, else <c>models</c>, from the test project <paramref name="file"/> is in (else the folder it runs in), and the TLC <c>PROPTASTIC_TLC</c> names.</summary>
    internal static ModelsPlace Of(string file, Assembly tests)
    {
        Setting.CheckAll();
        var root = Projects.Of(file, Path.GetDirectoryName(tests.Location) ?? "") ?? Directory.GetCurrentDirectory();
        var tlc = Setting.Tlc.Said() is { } jar ? Tlc.At(Path.GetFullPath(Path.Combine(root, jar))) : null;
        return new(Path.GetFullPath(Path.Combine(root, Setting.Models.Said() ?? "models")), tlc, root);
    }

    /// <summary>The folder of the TLA+ specs.</summary>
    internal string Specs => Path.Combine(Folder, "tla");

    /// <summary>The specs a stateful test follows: each <c>&lt;M&gt;.tla</c> with a <c>&lt;M&gt;.cfg</c> beside it, by name, in order.</summary>
    internal List<string> Followed =>
        !Directory.Exists(Specs)
            ? []
            : [.. Directory.GetFiles(Specs, "*.cfg").Select(Path.GetFileNameWithoutExtension).OfType<string>()
                .Where(spec => System.IO.File.Exists(File(spec + ".tla"))).Order(StringComparer.Ordinal)];

    /// <summary>The file <paramref name="name"/> among the specs.</summary>
    internal string File(string name) => Path.Combine(Specs, name);

    /// <summary><paramref name="file"/> as a line names it: from the project's folder when it's in it, <c>models/tla/BigCounter.tla</c>; else its whole path.</summary>
    internal string Named(string file)
    {
        var full = Path.GetFullPath(file);
        return Root is { } root && Path.GetRelativePath(root, full) is var relative && !relative.StartsWith("..", StringComparison.Ordinal) && !Path.IsPathRooted(relative)
            ? relative.Replace('\\', '/')
            : full;
    }

    /// <summary>Builds the models with <paramref name="lake"/>: what it did, a line each. Without TLC, the Lean models are built before it's refused.</summary>
    internal List<string> Built(Lake lake)
    {
        var specs = Followed;
        if (Tlc is null && specs.Count > 0)
        {
            throw new ModelsFailure(Untested(specs[0]).Message) { Said = LeanBuilt(lake) };
        }
        var said = new List<string>();
        var work = Directory.CreateTempSubdirectory("proptastic-models-").FullName;
        try
        {
            foreach (var spec in specs)
            {
                said.AddRange(Written(spec, Path.Combine(work, spec)));
            }
        }
        finally
        {
            Directory.Delete(work, recursive: true);
        }
        return [.. said, .. LeanBuilt(lake)];
    }

    private List<string> LeanBuilt(Lake lake)
    {
        var project = Path.Combine(Folder, "lean");
        return lake.Built(project, Named(project));
    }

    /// <summary>Why spec <paramref name="spec"/> can't be checked: there's no TLC.</summary>
    internal ModelsFailure Untested(string spec) => new($"proptastic: set PROPTASTIC_TLC to TLC's tla2tools.jar, to check {Named(File(spec + ".tla"))}");

    /// <summary>Spec <paramref name="spec"/>'s graph dumped into <paramref name="work"/> and written beside it, or deleted when it has too many states for one: what was done.</summary>
    private List<string> Written(string spec, string work)
    {
        var committed = File(spec + ".dot");
        if (Dumped(spec, work) is not { } dot)
        {
            var deleted = System.IO.File.Exists(committed);
            System.IO.File.Delete(committed);
            return [.. deleted ? [$"proptastic: deleted {Named(committed)}"] : Array.Empty<string>(), Undumped(spec)];
        }
        try
        {
            System.IO.File.Copy(dot, committed, overwrite: true);
        }
        catch (IOException unwritten)
        {
            throw new ModelsFailure($"proptastic: couldn't write {Named(committed)}: {unwritten.Message}");
        }
        return [$"proptastic: wrote {Named(committed)}"];
    }

    /// <summary>Why spec <paramref name="spec"/> has no graph: more states than a graph worth committing.</summary>
    internal string Undumped(string spec) =>
        $"proptastic: {Named(File(spec + ".tla"))} has more than {FollowedModule.MostStatesSaid} states, too many for a graph worth committing, "
        + "so none is written: a test follows it by TLC traces";

    /// <summary>Checks each graph is the one TLC dumps: refused naming those that aren't.</summary>
    internal void Checked()
    {
        var work = Directory.CreateTempSubdirectory("proptastic-models-").FullName;
        var drifted = new List<string>();
        try
        {
            foreach (var spec in Followed)
            {
                var committed = File(spec + ".dot");
                var same = Dumped(spec, Path.Combine(work, spec)) is { } dot ? Same(dot, committed) : !System.IO.File.Exists(committed);
                if (!same)
                {
                    drifted.Add(Named(committed));
                }
            }
        }
        finally
        {
            Directory.Delete(work, recursive: true);
        }
        if (drifted.Count > 0)
        {
            var (are, graphs, them) = drifted.Count == 1 ? ("isn't", "graph", "it") : ("aren't", "graphs", "them");
            throw new ModelsFailure($"proptastic: {string.Join(", ", drifted)} {are} the {graphs} TLC dumps from the spec: Models.Build() writes {them} again, to commit");
        }
    }

    /// <summary>Whether <paramref name="committed"/> is the graph <paramref name="dumped"/>, its lines in any order: a graph has no blank line.</summary>
    internal static bool Same(string dumped, string committed)
    {
        static List<string>? Sorted(string file) =>
            System.IO.File.Exists(file) ? [.. System.IO.File.ReadAllText(file).ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries).Order(StringComparer.Ordinal)] : null;
        return Sorted(dumped) is { } one && Sorted(committed) is { } other && one.SequenceEqual(other);
    }

    /// <summary>
    /// Dumps spec <paramref name="spec"/>'s state graph into <paramref name="work"/>: the module
    /// that adds <c>last</c> to it, and the one TLC dumps the graph from, then TLC with
    /// <c>-deadlock</c>, as a test follows a spec, so a state with no step out is only the end of
    /// a run. The graph; null when the spec has more than 10,000 states, where TLC stops.
    /// </summary>
    internal string? Dumped(string spec, string work)
    {
        var tlc = Tlc ?? throw Untested(spec);
        FollowedModule followed;
        try
        {
            followed = FollowedModule.Of(Read(spec + ".tla"), Read(spec + ".cfg"));
        }
        catch (NotFollowable refused)
        {
            throw new ModelsFailure($"proptastic: {Named(File(spec))}.tla can't be followed: {refused.Message}");
        }
        var written = Path.Combine(work, "followed");
        Directory.CreateDirectory(written);
        foreach (var module in new[] { followed, followed.Graph })
        {
            System.IO.File.WriteAllText(Path.Combine(written, module.Name + ".tla"), module.Module);
            System.IO.File.WriteAllText(Path.Combine(written, module.Name + ".cfg"), module.Config);
        }
        return Dump(spec, followed.Graph.Name, tlc, work);
    }

    private string? Dump(string spec, string graph, Tlc tlc, string work)
    {
        string[] arguments =
        [
            "-Djava.io.tmpdir=" + work, "-DTLA-Library=" + Specs, "-cp", tlc.Jar, "tlc2.TLC", "-deadlock", "-workers", "1", "-fp", "1", "-metadir",
            Path.Combine(work, "states"), "-config", graph + ".cfg", "-dump", "dot,actionlabels", Path.Combine(work, spec), graph,
        ];
        (int Code, string Output) ended;
        try
        {
            ended = Proptastic.Specs.Tlc.Ran(tlc.Java, arguments, Path.Combine(work, "followed"), Limit);
        }
        catch (TlcFailure untold)
        {
            throw new ModelsFailure("proptastic: " + untold.Message);
        }
        if (ended.Output.Contains("Invariant FollowedStates is violated", StringComparison.Ordinal))
        {
            return null;
        }
        var dot = Path.Combine(work, spec + ".dot");
        return ended.Code == 0 && System.IO.File.Exists(dot)
            ? dot
            : throw new ModelsFailure($"proptastic: TLC couldn't check {spec}.tla (exit {ended.Code}), so its graph wasn't dumped:\n{ended.Output.Trim()}");
    }

    private string Read(string name)
    {
        try
        {
            return System.IO.File.ReadAllText(File(name));
        }
        catch (IOException unread)
        {
            throw new ModelsFailure($"proptastic: couldn't read {Named(File(name))}: {unread.Message}");
        }
    }
}

/// <summary>Lean's Lake, where elan installs it: the places to look for it, each on the <c>PATH</c>, then <c>ELAN_HOME</c>'s <c>bin</c>, else <c>~/.elan/bin</c>.</summary>
internal sealed class Lake(IReadOnlyList<string> places)
{
    internal Lake()
        : this(Places())
    {
    }

    private static readonly string[] Lakefiles = ["lakefile.toml", "lakefile.lean"];

    internal IReadOnlyList<string> PlacesLooked => places;

    private static List<string> Places()
    {
        var places = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries).ToList();
        var elan = Environment.GetEnvironmentVariable("ELAN_HOME") is { Length: > 0 } given
            ? given
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".elan");
        places.Add(Path.Combine(elan, "bin"));
        return places;
    }

    /// <summary>The first <c>lake</c> in its places.</summary>
    internal string? Found => places.SelectMany(place => new[] { Path.Combine(place, "lake"), Path.Combine(place, "lake.exe") }).FirstOrDefault(System.IO.File.Exists);

    /// <summary><c>lake build</c> in <paramref name="project"/>, which a line names <paramref name="named"/>, when it's a Lake project: what it said. Without Lake, how to install it; refused when the build fails.</summary>
    internal List<string> Built(string project, string named)
    {
        if (!Lakefiles.Any(name => System.IO.File.Exists(Path.Combine(project, name))))
        {
            return [];
        }
        if (Found is not { } lake)
        {
            return
            [
                $"proptastic: Lean's lake isn't installed, so the Lean models in {named} weren't built: install elan (https://lean-lang.org/install), "
                + "which installs the Lean its lean-toolchain names. A property that follows one fails until it's built.",
            ];
        }
        var ended = LakeBuild(lake, project);
        return ended.Code == 0
            ? [.. ended.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries)]
            : throw new ModelsFailure($"proptastic: lake build failed in {named} (exit {ended.Code}):\n{ended.Output.Trim()}");
    }

    /// <summary>How <c>lake build</c> ended in <paramref name="project"/>, and what it printed; refused where it couldn't run.</summary>
    private static (int Code, string Output) LakeBuild(string lake, string project)
    {
        try
        {
            return Tlc.Ran(lake, ["build"], project, ModelsPlace.Limit);
        }
        catch (TlcFailure unstarted)
        {
            throw new ModelsFailure("proptastic: " + unstarted.Message);
        }
    }
}
