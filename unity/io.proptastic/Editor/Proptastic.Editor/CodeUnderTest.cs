using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Compilation;

namespace Proptastic.Unity
{
    /// <summary>
    /// Lists the code under test, for the post-processor that gives it switch points: the
    /// project's assemblies the tests reference, those that reference proptastic, and what those
    /// reference in turn, but Unity's own. The post-processor runs outside the editor, on one
    /// assembly at a time, and can't see the tests when it rewrites what they test, so the list is
    /// written as the editor loads, and when it changes, the scripts are compiled again with it.
    /// </summary>
    [InitializeOnLoad]
    internal static class CodeUnderTest
    {
        static CodeUnderTest() => Write();

        /// <summary>Writes the list, compiling the scripts again where it changed.</summary>
        private static void Write()
        {
            var assemblies = CompilationPipeline.GetAssemblies(AssembliesType.Editor);
            var tests = assemblies.Where(UsesProptastic).ToList();
            var underTest = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var test in tests)
            {
                Walk(test.assemblyReferences, underTest);
            }
            underTest.ExceptWith(tests.Select(test => test.name));
            var listed = string.Concat(underTest.Select(name => name + "\n"));
            var file = "Library/Proptastic/CodeUnderTest.txt";
            if (File.Exists(file) && File.ReadAllText(file) == listed)
            {
                return;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllText(file, listed);
            CompilationPipeline.RequestScriptCompilation(RequestScriptCompilationOptions.CleanBuildCache);
        }

        private static bool UsesProptastic(Assembly assembly) =>
            assembly.compiledAssemblyReferences.Any(reference => Path.GetFileNameWithoutExtension(reference) == "Proptastic");

        private static void Walk(IEnumerable<Assembly> references, ISet<string> underTest)
        {
            foreach (var reference in references.Where(reference => !reference.name.StartsWith("Unity", StringComparison.Ordinal)))
            {
                if (underTest.Add(reference.name))
                {
                    Walk(reference.assemblyReferences, underTest);
                }
            }
        }
    }
}
