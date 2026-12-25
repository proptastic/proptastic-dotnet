using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Proptastic.Modelling;

/// <summary>
/// Which version of a Lean model a property followed, when its first line gives none (decision
/// 37): its Lake package's <c>version</c>, else <c>sha256:</c> and the first 8 hex digits of a
/// SHA-256 over its sources, which changes whenever they do. The sources are each <c>.lean</c> file
/// outside <c>.lake</c>, the lakefile, <c>lean-toolchain</c> and <c>lake-manifest.json</c>, each
/// as its path from the project, with <c>/</c>, then its bytes, in path order, as every edition
/// hashes them.
/// </summary>
internal static partial class LakeVersion
{
    private static readonly HashSet<string> Named = ["lakefile.toml", "lakefile.lean", "lean-toolchain", "lake-manifest.json"];

    /// <summary>The Lake project at <paramref name="project"/>'s version; null when there's no lakefile there to read.</summary>
    internal static string? Of(string project)
    {
        if (Read(project, "lakefile.toml") is { } toml)
        {
            return FromToml(toml) ?? Hash(project);
        }
        return Read(project, "lakefile.lean") is { } lean ? FromLean(lean) ?? Hash(project) : null;
    }

    private static string? Read(string project, string name)
    {
        var file = Path.Combine(project, name);
        return File.Exists(file) ? File.ReadAllText(file) : null;
    }

    /// <summary><c>version = "0.1.0"</c> at the start of a line of a lakefile.toml, before its first table.</summary>
    internal static string? FromToml(string text)
    {
        foreach (var line in text.Split('\n'))
        {
            if (line.StartsWith('['))
            {
                return null;
            }
            if (TomlVersion().Match(line) is { Success: true } found)
            {
                return found.Groups["version"].Value;
            }
        }
        return null;
    }

    /// <summary><c>version := v!"0.1.0"</c> in a lakefile.lean, <c>version</c> a word of its own.</summary>
    internal static string? FromLean(string text) =>
        LeanVersion().Match(text) is { Success: true } found ? found.Groups["version"].Value : null;

    [GeneratedRegex("^version\\s*=\\s*\"(?<version>[^\"]+)\"")]
    private static partial Regex TomlVersion();

    [GeneratedRegex("(?<![A-Za-z0-9_])version\\s*:=\\s*v!\"(?<version>[^\"]+)\"")]
    private static partial Regex LeanVersion();

    /// <summary><c>sha256:954f65bb</c>: each of the sources' path from <paramref name="project"/> and its bytes, in path order.</summary>
    internal static string Hash(string project) => Hash(project, Sources(project).Select(source => source.File));

    /// <summary><c>sha256:954f65bb</c>: each of <paramref name="files"/> by its path from <paramref name="root"/> and its bytes, in path order.</summary>
    internal static string Hash(string root, IEnumerable<string> files)
    {
        var bytes = new List<byte>();
        var named = files.Select(file => (Path: System.IO.Path.GetRelativePath(root, file).Replace('\\', '/'), File: file));
        foreach (var (path, file) in named.OrderBy(source => source.Path, StringComparer.Ordinal))
        {
            bytes.AddRange(Encoding.UTF8.GetBytes(path));
            bytes.AddRange(System.IO.File.ReadAllBytes(file));
        }
        return "sha256:" + Convert.ToHexStringLower(SHA256.HashData([.. bytes])[..4]);
    }

    /// <summary>Each source of the Lake project at <paramref name="project"/>, outside <c>.lake</c>, by its path from it.</summary>
    private static IEnumerable<(string Path, string File)> Sources(string project)
    {
        var folders = new Stack<string>([project]);
        while (folders.TryPop(out var folder))
        {
            foreach (var inside in Directory.EnumerateDirectories(folder).Where(inside => Path.GetFileName(inside) != ".lake"))
            {
                folders.Push(inside);
            }
            foreach (var file in Directory.EnumerateFiles(folder).Where(file => file.EndsWith(".lean", StringComparison.Ordinal) || Named.Contains(Path.GetFileName(file))))
            {
                yield return (Path.GetRelativePath(project, file).Replace('\\', '/'), file);
            }
        }
    }
}
