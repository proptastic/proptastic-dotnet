using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;

namespace Proptastic.Files;

/// <summary>
/// The test project's folder, the one its <c>.csproj</c>, <c>.fsproj</c> or <c>.vbproj</c> is in,
/// where the corpus goes: found from the file a property's check is called in,
/// <c>[CallerFilePath]</c> or F#'s stack frame, walking up to the nearest project file, never from
/// the process's working folder, which <c>dotnet test</c> makes the build's output folder. A Unity
/// project, whose <c>.csproj</c> files only an IDE asks Unity for, is the folder with its
/// <c>ProjectSettings/ProjectVersion.txt</c>.
/// </summary>
internal static class Projects
{
    /// <summary>The project files a test project's folder holds, one for each .NET language.</summary>
    private static readonly string[] ProjectFiles = ["*.csproj", "*.fsproj", "*.vbproj"];

    private static readonly ConcurrentDictionary<(string File, string Assembly), string?> Found = new();

    /// <summary>
    /// The folder of the project that holds <paramref name="callerFile"/>, the test assembly built
    /// to <paramref name="assemblyFolder"/>; null where it can't be found.
    /// </summary>
    internal static string? Of(string callerFile, string assemblyFolder) =>
        callerFile.Length == 0 ? null : Found.GetOrAdd((callerFile, assemblyFolder), key => Holding(OnDisk(key.File, key.Assembly)));

    /// <summary>
    /// Where <paramref name="callerFile"/> is on this machine. A deterministic build,
    /// <c>ContinuousIntegrationBuild</c>, writes source paths from the repository's root as
    /// <c>/_/tests/Bank.Tests/AccountTests.cs</c>, and a <c>PathMap</c> of one's own writes them
    /// as it says; such a path, not on disk, is looked for under each folder above the test
    /// assembly, which is built inside the repository: its longest tail first, the nearest folder
    /// first. Null where no tail is there.
    /// </summary>
    internal static string? OnDisk(string callerFile, string assemblyFolder)
    {
        if (Path.IsPathFullyQualified(callerFile) && File.Exists(callerFile))
        {
            return callerFile;
        }
        var parts = callerFile.Split('/', '\\').Where(part => part.Length > 0).ToArray();
        for (var first = 0; first < parts.Length; first++)
        {
            for (var folder = new DirectoryInfo(assemblyFolder); folder is not null; folder = folder.Parent)
            {
                var candidate = Path.Combine([folder.FullName, .. parts[first..]]);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
        }
        return null;
    }

    /// <summary>The nearest folder above <paramref name="file"/> with a project file in it, or a Unity project's; null where none is.</summary>
    internal static string? Holding(string? file)
    {
        for (var folder = file is null ? null : new FileInfo(file).Directory; folder is not null; folder = folder.Parent)
        {
            if (HasProject(folder))
            {
                return folder.FullName;
            }
        }
        return null;
    }

    private static bool HasProject(DirectoryInfo folder)
    {
        try
        {
            return ProjectFiles.Any(pattern => folder.EnumerateFiles(pattern).Any()) || File.Exists(Path.Combine(folder.FullName, "ProjectSettings", "ProjectVersion.txt"));
        }
        catch (Exception unreadable) when (unreadable is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
