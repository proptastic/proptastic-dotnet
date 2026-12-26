using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;

namespace Proptastic.Cover;

/// <summary>
/// The build step that gives plain code switch points: <c>proptastic-cover threads &lt;folder&gt;
/// &lt;tests&gt;</c>, which Proptastic's targets run after a build. Only where the tests take
/// steps on threads, <c>.Threads(n)</c> or F#'s <c>threads n</c>, or use <c>Proptastic.Sync</c>, a cheap look at what they
/// reference, does it rewrite the tests and the code under test that <see cref="Covering"/> picks,
/// each once; elsewhere it changes nothing and marks nothing.
/// </summary>
internal static class Switching
{
    /// <summary>The assembly the rewritten code calls.</summary>
    internal const string Library = "Proptastic.Sync";

    /// <summary>Rewrites the tests <paramref name="tests"/> in <paramref name="folder"/> and the code under test there, where the tests take steps on threads: each rewritten, none when they don't.</summary>
    internal static List<Covered> Rewrite(string folder, string tests)
    {
        var testsFile = Path.Combine(folder, tests + ".dll");
        if (!File.Exists(testsFile))
        {
            throw new InvalidOperationException($"{folder} has no {tests}.dll: build the tests first");
        }
        if (!Threaded(testsFile))
        {
            return [];
        }
        var libraryFile = Path.Combine(folder, Library + ".dll");
        if (!File.Exists(libraryFile))
        {
            throw new InvalidOperationException($"{folder} has no {Library}.dll: build the tests that reference Proptastic first");
        }
        using var library = ModuleDefinition.ReadModule(libraryFile, new ReaderParameters { InMemory = true });
        var rewriter = new SwitchPoints(library);
        return [.. Covering.Chosen(folder, tests, []).Prepend(testsFile).Select(file => One(rewriter, folder, file, file != testsFile))];
    }

    /// <summary>Whether the tests in <paramref name="file"/> take steps on threads or use Proptastic.Sync: by what they reference, read without their bodies.</summary>
    internal static bool Threaded(string file)
    {
        using var module = ModuleDefinition.ReadModule(file, new ReaderParameters { InMemory = true });
        return module.AssemblyReferences.Any(reference => reference.Name == Library)
            || module.GetTypeReferences().Any(type => type.FullName is "Proptastic.ThreadedProperty`1" or "Proptastic.FSharp.ThreadedProperty`1");
    }

    private static Covered One(SwitchPoints rewriter, string folder, string file, bool underTest)
    {
        using var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(folder);
        var symbols = Covering.HasSymbols(file);
        using var module = ModuleDefinition.ReadModule(file, new ReaderParameters { InMemory = true, ReadSymbols = symbols, AssemblyResolver = resolver });
        if (SwitchPoints.Marked(module))
        {
            return new Covered(Path.GetFileNameWithoutExtension(file), 0);
        }
        var places = rewriter.Rewrite(module, underTest);
        module.Write(file, new WriterParameters { WriteSymbols = symbols });
        return new Covered(Path.GetFileNameWithoutExtension(file), places);
    }
}
