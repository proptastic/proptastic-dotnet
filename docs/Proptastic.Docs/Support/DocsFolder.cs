// What the docs' tests share: where the docs are, and holding what's kept to what a run made now.
// `PROPTASTIC_DOCS_WRITE=1` writes them again (`just docs-output`).
using System.Runtime.CompilerServices;
using Xunit;

namespace Proptastic.Docs.Support;

/// <summary>The docs folder, and whether this run writes what's kept rather than checks it.</summary>
internal static class DocsFolder
{
    /// <summary><c>docs/</c> in the repository, found from this file's place in it.</summary>
    internal static string Root { get; } = Up(Here(), 3);

    /// <summary>The repository's root, above <c>docs/</c>.</summary>
    internal static string Repository { get; } = Up(Root, 1);

    /// <summary><c>docs/output</c>, where each page's captures are, by page.</summary>
    internal static string Output => Path.Combine(Root, "output");

    /// <summary>The Unity guide's code, in the Unity project that tests the package.</summary>
    internal static string UnityGuide => Path.Combine(Repository, "unity", "tests", "Assets", "Tests", "EditMode", "Guide");

    /// <summary>What the Unity guide's properties printed in Unity, which its tests hold a run there to.</summary>
    internal static string UnityCaptures => Path.Combine(Repository, "unity", "tests", "captures");

    /// <summary>Whether this run writes what's kept, <c>PROPTASTIC_DOCS_WRITE=1</c>, rather than checks it.</summary>
    internal static bool Writing => Environment.GetEnvironmentVariable("PROPTASTIC_DOCS_WRITE") == "1";

    /// <summary>The file's text, or nothing where there's no file.</summary>
    internal static string Read(string file) => File.Exists(file) ? File.ReadAllText(file) : "";

    /// <summary>
    /// Holds <paramref name="file"/> to <paramref name="now"/>, or writes it when the docs are being
    /// written: <paramref name="name"/> is what a failure calls it.
    /// </summary>
    internal static void Hold(string file, string now, string name)
    {
        if (Read(file) == now)
        {
            return;
        }
        Assert.True(Writing, $"docs/{name} isn't what the run makes now (just docs-output):\n{now}");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, now);
    }

    /// <summary>Fails on a capture in <paramref name="page"/>'s folder that none of <paramref name="kept"/> makes, or takes it out when writing.</summary>
    internal static void Stale(string page, ISet<string> kept)
    {
        var folder = Path.Combine(Output, page);
        if (!Directory.Exists(folder))
        {
            return;
        }
        var names = Directory.GetFiles(folder).Select(file => Path.GetFileName(file)).Order(StringComparer.Ordinal);
        foreach (var name in names.Where(name => !kept.Contains(name)))
        {
            Assert.True(Writing, $"docs/output/{page}/{name} is no test's capture: take it off its page");
            File.Delete(Path.Combine(folder, name));
        }
    }

    private static string Here([CallerFilePath] string path = "") => path;

    private static string Up(string path, int levels) =>
        Enumerable.Range(0, levels).Aggregate(path, (at, _) => Path.GetDirectoryName(at)!);
}
