using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
    internal static List<string> Chosen(string folder, string tests, IReadOnlyCollection<string> named) =>
        [.. Directory.EnumerateFiles(folder, "*.dll")
            .Where(file => named.Count > 0
                ? named.Contains(Path.GetFileNameWithoutExtension(file))
                : Ours(file, tests))
            .Order(StringComparer.Ordinal)];

    /// <summary>Whether <paramref name="file"/> is the code under test by default: built here, with its PDB, and none of those never rewritten.</summary>
    private static bool Ours(string file, string tests)
    {
        var name = Path.GetFileNameWithoutExtension(file);
        return name != tests
            && !Never.Any(start => name.StartsWith(start, StringComparison.Ordinal))
            && File.Exists(Path.ChangeExtension(file, ".pdb"));
    }

    private static Covered One(Rewriter rewriter, string folder, string file)
    {
        var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(folder);
        var symbols = File.Exists(Path.ChangeExtension(file, ".pdb"));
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
