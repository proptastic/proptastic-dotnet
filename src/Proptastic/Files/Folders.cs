using System;
using System.IO;
using System.Reflection;
using Proptastic.Running;

namespace Proptastic.Files;

/// <summary>
/// Where proptastic keeps what a run leaves: its folder, for saved counterexamples (and later the
/// events and the manifest), <c>PROPTASTIC_DIR</c>, else one <c>proptastic</c> folder in the test
/// project's <c>bin</c>, shared by every configuration and target framework, as Rust's
/// <c>target/proptastic</c> is shared by every profile.
/// </summary>
internal static class Folders
{
    /// <summary>proptastic's folder in a project's <c>bin</c>.</summary>
    internal const string Folder = "proptastic";

    /// <summary>How many folders above the test assembly's the project's <c>bin</c> may be: <c>bin/Debug/net10.0/linux-x64</c>.</summary>
    private const int Deepest = 3;

    /// <summary>proptastic's folder for the tests in <paramref name="tests"/>: <c>PROPTASTIC_DIR</c>, else the project's <c>bin/proptastic</c>.</summary>
    internal static string Kept(Assembly tests) =>
        Settings.Said("PROPTASTIC_DIR") is { } said ? Path.GetFullPath(said) : Path.Combine(Bin(AssemblyFolder(tests)), Folder);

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
                return folder.Parent is { } parent && Named(parent, "artifacts") && below is not null ? below.FullName : folder.FullName;
            }
            below = folder;
            folder = folder.Parent;
        }
        return Path.GetFullPath(assemblyFolder);
    }

    /// <summary>The folder <paramref name="tests"/> was loaded from, or the app's where it wasn't loaded from a file.</summary>
    private static string AssemblyFolder(Assembly tests) =>
        Path.GetDirectoryName(tests.Location) is { Length: > 0 } folder ? folder : AppContext.BaseDirectory;

    private static bool Named(DirectoryInfo folder, string name) =>
        string.Equals(folder.Name, name, StringComparison.OrdinalIgnoreCase);
}
