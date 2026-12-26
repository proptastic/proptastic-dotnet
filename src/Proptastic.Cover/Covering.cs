using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection.PortableExecutable;
using System.Text.Json;
using Mono.Cecil;

namespace Proptastic.Cover;

/// <summary>One assembly rewritten: its name and how many probes it has.</summary>
internal sealed record Covered(string Name, int Probes);

/// <summary>
/// The code under test in a build's output folder, rewritten in place for coverage: each
/// assembly named, or, unless names are given, each with its PDB beside it that isn't the test
/// assembly's, proptastic's, a test framework's or the platform's, as a project's own build writes
/// a PDB and a package's seldom does.
/// </summary>
internal static class Covering
{
    /// <summary>The library whose <c>Probes</c> the rewritten code calls.</summary>
    internal const string Library = "Proptastic";

    /// <summary>The starts of the names of assemblies never rewritten unless named.</summary>
    private static readonly string[] Never =
        ["Proptastic", "proptastic-cover", "xunit", "Xunit", "NUnit", "nunit", "MSTest", "Microsoft.", "System.", "testhost", "Mono.Cecil"];

    /// <summary>
    /// Rewrites the code under test in <paramref name="folder"/>, whose tests are
    /// <paramref name="tests"/>, or the assemblies <paramref name="named"/>: each rewritten.
    /// </summary>
    internal static List<Covered> Rewrite(string folder, string tests, IReadOnlyCollection<string> named)
    {
        var libraryFile = Path.Combine(folder, Library + ".dll");
        if (!File.Exists(libraryFile))
        {
            throw new InvalidOperationException($"{folder} has no {Library}.dll: build the tests that reference it first");
        }
        using var library = ModuleDefinition.ReadModule(libraryFile, new ReaderParameters { InMemory = true });
        var rewriter = new Rewriter(library);
        var covered = new List<Covered>();
        foreach (var file in Chosen(folder, tests, named))
        {
            covered.Add(One(rewriter, folder, file));
        }
        return covered;
    }

    /// <summary>The assemblies of <paramref name="folder"/> to rewrite, in order of their names.</summary>
    internal static List<string> Chosen(string folder, string tests, IReadOnlyCollection<string> named)
    {
        var projects = Projects(folder, tests);
        return [.. Directory.EnumerateFiles(folder, "*.dll")
            .Where(file => named.Count > 0
                ? named.Contains(Path.GetFileNameWithoutExtension(file))
                : Ours(file, tests, projects))
            .Order(StringComparer.Ordinal)];
    }

    /// <summary>
    /// Whether <paramref name="file"/> is the code under test by default: built here, with its PDB
    /// beside it or a project the tests reference, its PDB embedded, and none of those never rewritten.
    /// </summary>
    private static bool Ours(string file, string tests, IReadOnlySet<string> projects)
    {
        var name = Path.GetFileNameWithoutExtension(file);
        return name != tests
            && !Never.Any(start => name.StartsWith(start, StringComparison.Ordinal))
            && (File.Exists(Path.ChangeExtension(file, ".pdb")) || (projects.Contains(name) && HasSymbols(file)));
    }

    /// <summary>
    /// The assemblies the projects the tests reference built, by name, as the tests'
    /// <c>deps.json</c> lists them: none where it can't be read.
    /// </summary>
    internal static IReadOnlySet<string> Projects(string folder, string tests)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        try
        {
            using var deps = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, tests + ".deps.json")));
            var root = deps.RootElement;
            var projects = ProjectLibraries(root);
            foreach (var target in root.GetProperty("targets").EnumerateObject())
            {
                foreach (var library in target.Value.EnumerateObject().Where(library => projects.Contains(library.Name)))
                {
                    if (library.Value.TryGetProperty("runtime", out var runtime))
                    {
                        names.UnionWith(runtime.EnumerateObject().Select(dll => Path.GetFileNameWithoutExtension(dll.Name)));
                    }
                }
            }
        }
        catch (Exception unread) when (unread is IOException or JsonException or KeyNotFoundException or InvalidOperationException or UnauthorizedAccessException)
        {
            return names;
        }
        return names;
    }

    /// <summary>The libraries of <paramref name="root"/>, a <c>deps.json</c>, that are projects, by name.</summary>
    private static HashSet<string> ProjectLibraries(JsonElement root) =>
        root.GetProperty("libraries").EnumerateObject()
            .Where(library => library.Value.TryGetProperty("type", out var type) && type.ValueEquals("project"))
            .Select(library => library.Name)
            .ToHashSet(StringComparer.Ordinal);

    /// <summary>
    /// Whether <paramref name="file"/> has a PDB: beside it, or embedded in it, as a project with
    /// <c>DebugType</c> <c>embedded</c> builds it.
    /// </summary>
    internal static bool HasSymbols(string file)
    {
        if (File.Exists(Path.ChangeExtension(file, ".pdb")))
        {
            return true;
        }
        try
        {
            using var stream = File.OpenRead(file);
            using var reader = new PEReader(stream);
            return reader.ReadDebugDirectory().Any(entry => entry.Type == DebugDirectoryEntryType.EmbeddedPortablePdb);
        }
        catch (BadImageFormatException)
        {
            return false;
        }
    }

    private static Covered One(Rewriter rewriter, string folder, string file)
    {
        var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(folder);
        var symbols = HasSymbols(file);
        int probes;
        using (var module = ModuleDefinition.ReadModule(file, new ReaderParameters { InMemory = true, ReadSymbols = symbols, AssemblyResolver = resolver }))
        {
            probes = rewriter.Rewrite(module);
            if (probes > 0)
            {
                module.Write(file, new WriterParameters { WriteSymbols = symbols });
            }
        }
        resolver.Dispose();
        return new Covered(Path.GetFileNameWithoutExtension(file), probes);
    }
}
