using System.Collections.Generic;
using System.IO;
using Unity.CompilationPipeline.Common.Diagnostics;
using Unity.CompilationPipeline.Common.ILPostProcessing;

namespace Proptastic.Unity
{
    /// <summary>
    /// Gives what the editor compiles switch points, as proptastic's build step does after
    /// <c>dotnet build</c>: the tests that use proptastic, and the code under test, what they
    /// reference, as the package's editor script lists it. A player's assemblies are never
    /// rewritten. Unity runs a post-processor only from an assembly named <c>Unity.*.CodeGen</c> it
    /// compiles, so the rewrite is Proptastic.Unity's, and this asks it.
    /// </summary>
    public sealed class SwitchPointsPostProcessor : ILPostProcessor
    {
        /// <inheritdoc />
        public override ILPostProcessor GetInstance() => this;

        /// <inheritdoc />
        public override bool WillProcess(ICompiledAssembly compiledAssembly) =>
            Rewrite.Wanted(Of(compiledAssembly), Rewrite.Listed(Directory.GetCurrentDirectory()));

        /// <inheritdoc />
        public override ILPostProcessResult Process(ICompiledAssembly compiledAssembly)
        {
            var compiled = Of(compiledAssembly);
            var listed = Rewrite.Listed(Directory.GetCurrentDirectory());
            var diagnostics = new List<DiagnosticMessage>();
            if (Rewrite.Tests(compiled) && listed is null)
            {
                diagnostics.Add(new DiagnosticMessage { DiagnosticType = DiagnosticType.Warning, MessageData = Rewrite.Unlisted });
            }
            var assembly = compiledAssembly.InMemoryAssembly;
            var (image, symbols) = Rewrite.Rewritten((assembly.PeData, assembly.PdbData), compiled, listed);
            return new ILPostProcessResult(new InMemoryAssembly(image, symbols), diagnostics);
        }

        private static Compiled Of(ICompiledAssembly compiledAssembly) =>
            new Compiled(compiledAssembly.Name, compiledAssembly.Defines, compiledAssembly.References);
    }
}
