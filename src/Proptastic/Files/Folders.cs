using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Proptastic.Running;

namespace Proptastic.Files;

/// <summary>
/// Where proptastic keeps what a run leaves: its folder, for saved counterexamples (and later the
/// events and the manifest), <c>PROPTASTIC_DIR</c>, else one <c>proptastic</c> folder in the test
/// project's <c>bin</c>, shared by every configuration and target framework, as Rust's
/// <c>target/proptastic</c> is shared by every profile, a Godot game's own <c>bin</c> included;
/// and the corpus's root, beside the project's <c>.csproj</c>.
/// </summary>
internal static class Folders
{
    /// <summary>proptastic's folder in a project's <c>bin</c>.</summary>
    internal const string Folder = "proptastic";

    /// <summary>How many folders above the test assembly's the project's <c>bin</c> may be: <c>bin/Debug/net10.0/linux-x64</c>.</summary>
    private const int Deepest = 3;

    /// <summary>The words <c>PROPTASTIC_CORPUS</c> turns the corpus off with.</summary>
    private static readonly string[] Off = ["off", "false", "none"];

    /// <summary>
    /// proptastic's folder for the tests built to <paramref name="assemblyFolder"/>:
    /// <c>PROPTASTIC_DIR</c>, a relative one from the project's folder,
    /// <paramref name="project"/>; else the project's <c>bin/proptastic</c>.
    /// </summary>
    internal static string Kept(string assemblyFolder, string? project) =>
        Setting.Dir.Said() is { } said ? From(project, said) : Path.Combine(Bin(assemblyFolder), Folder);

    /// <summary>
    /// The corpus's root: <c>PROPTASTIC_CORPUS</c>, a relative one from the project's folder, or
    /// none when it says <c>off</c>; else <c>.proptastic/corpus</c> in the project's folder,
    /// <paramref name="project"/>; and with no project found, <c>corpus</c> in proptastic's
    /// folder, <paramref name="kept"/>, so it's still kept, and where git won't see it.
    /// </summary>
    internal static string? Corpus(string? project, string kept)
    {
        if (Setting.Corpus.Said() is { } said)
        {
            return Off.Contains(said.Trim(), StringComparer.OrdinalIgnoreCase) ? null : From(project, said);
        }
        return project is not null ? Path.Combine(project, ProjectFolder.Name, "corpus") : Path.Combine(kept, "corpus");
    }

    /// <summary>
    /// Where a search keeps its inputs (decision 56): <c>fuzz</c> beside the corpus, in the
    /// folder that holds it, <c>.proptastic/fuzz</c> in the project's folder unless
    /// <c>PROPTASTIC_CORPUS</c> moves it; where the corpus is off, <c>.proptastic/fuzz</c> in the
    /// project's folder, <paramref name="project"/>, or with no project found, <c>fuzz</c> in
    /// proptastic's folder, <paramref name="kept"/>.
    /// </summary>
    internal static string Fuzz(string? project, string kept) =>
        Corpus(project, kept) is { } corpus && Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(corpus)) is { } beside
            ? Path.Combine(beside, "fuzz")
            : project is not null ? Path.Combine(project, ProjectFolder.Name, "fuzz") : Path.Combine(kept, "fuzz");

    /// <summary><paramref name="said"/> as a full path, a relative one taken from <paramref name="project"/>, else the working folder.</summary>
    private static string From(string? project, string said) =>
        project is not null ? Path.GetFullPath(said, project) : Path.GetFullPath(said);

    /// <summary>
    /// The test project's <c>bin</c>, found from <paramref name="assemblyFolder"/>, the folder the
    /// test assembly was built to. The nearest folder named <c>bin</c> at most three above it,
    /// <c>bin/Debug/net10.0/linux-x64</c> at its deepest; under <c>UseArtifactsOutput</c>, where
    /// it's <c>artifacts/bin/&lt;project&gt;/debug</c>, the project's own folder in that
    /// <c>bin</c>. With no <c>bin</c> there, as an <c>OutputPath</c> of your own may leave it,
    /// the assembly's own folder.
    /// </summary>
    internal static string Bin(string assemblyFolder)
    {
        var folder = new DirectoryInfo(assemblyFolder);
        DirectoryInfo? below = null;
        for (var up = 0; up <= Deepest && folder is not null; up++)
        {
            if (Named(folder, "bin"))
            {
                if (Godot(folder) is { } game)
                {
                    return Path.Combine(game, "bin");
                }
                return folder.Parent is { } parent && Named(parent, "artifacts") && below is not null ? below.FullName : folder.FullName;
            }
            below = folder;
            folder = folder.Parent;
        }
        return Path.GetFullPath(assemblyFolder);
    }

    /// <summary>
    /// The Godot project whose build <paramref name="bin"/> is: Godot builds a game's C# to
    /// <c>.godot/mono/temp/bin</c>, a cache the editor clears, and where the CLI doesn't look, so a
    /// game's runs in the engine keep their files in the game's own <c>bin/proptastic</c>, as a
    /// test project's do. Null for any other <c>bin</c>.
    /// </summary>
    private static string? Godot(DirectoryInfo bin) =>
        bin.Parent is { } temp && Named(temp, "temp")
        && temp.Parent is { } mono && Named(mono, "mono")
        && mono.Parent is { } cache && Named(cache, ".godot")
        && cache.Parent is { } game
            ? game.FullName
            : null;

    /// <summary>
    /// Leaves an empty <c>.gdignore</c> in <paramref name="kept"/>, proptastic's folder, where it's
    /// a Godot project's, so the editor doesn't import the files a run keeps there.
    /// </summary>
    internal static void HiddenFromGodot(string kept)
    {
        if (Directory.GetParent(kept) is not { } bin || bin.Parent is not { } game || !File.Exists(Path.Combine(game.FullName, "project.godot")))
        {
            return;
        }
        var ignore = Path.Combine(kept, ".gdignore");
        if (!File.Exists(ignore))
        {
            Directory.CreateDirectory(kept);
            File.WriteAllText(ignore, "");
        }
    }

    /// <summary>The folder <paramref name="tests"/> was loaded from, or the app's where it wasn't loaded from a file.</summary>
    internal static string AssemblyFolder(Assembly tests) =>
        Path.GetDirectoryName(tests.Location) is { Length: > 0 } folder ? folder : AppContext.BaseDirectory;

    private static bool Named(DirectoryInfo folder, string name) =>
        string.Equals(folder.Name, name, StringComparison.OrdinalIgnoreCase);
}
