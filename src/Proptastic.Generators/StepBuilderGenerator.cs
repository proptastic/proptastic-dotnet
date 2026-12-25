using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Proptastic.Generators;

/// <summary>
/// The step builder: beside each interface marked <c>[StepBuilder]</c> it writes
/// <c>&lt;Name&gt;Steps</c>, a typed method per step, and <c>&lt;Name&gt;Step</c>, a pin method per
/// step and a reference per handles' name; or, where a method can't be a step, an error saying
/// why (decision 38).
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class StepBuilderGenerator : IIncrementalGenerator
{
    /// <summary>The attribute's full name, as the compiler finds it.</summary>
    private const string Marker = "Proptastic.StepBuilderAttribute";

    /// <inheritdoc/>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var interfaces = context.SyntaxProvider.ForAttributeWithMetadataName(
            Marker,
            static (node, _) => node is InterfaceDeclarationSyntax,
            static (attributed, _) => StepInterface.Read((INamedTypeSymbol)attributed.TargetSymbol));
        context.RegisterSourceOutput(interfaces, static (output, read) =>
        {
            foreach (var refusal in read.Refused)
            {
                output.ReportDiagnostic(refusal);
            }
            if (read.Refused.Count == 0)
            {
                output.AddSource(read.HintName, StepSources.Of(read));
            }
        });
    }
}
