using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Proptastic.Generators;

/// <summary>
/// A property built and dropped: a chain from <c>ForAll(…)</c> that ends without <c>.Check(…)</c>
/// as a statement of its own, which runs nothing, so its test passes whatever the code does. A
/// warning, PT0013, naming the property's type.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UncheckedAnalyzer : DiagnosticAnalyzer
{
    /// <summary>The types a chain is until it's checked, in <c>Proptastic</c>: each runs only by its <c>Check</c>.</summary>
    private static readonly ImmutableHashSet<string> Unchecked =
        ImmutableHashSet.Create("Property", "StatefulProperty", "ThreadedProperty");

    internal static readonly DiagnosticDescriptor NeverChecked = new(
        "PT0013",
        "A property never checked",
        "this {0} is built and dropped, so it runs nothing and its test passes: end it with .Check(…)",
        "Proptastic.Usage",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: "https://github.com/proptastic/proptastic-dotnet#what-the-compiler-says");

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [NeverChecked];

    /// <inheritdoc />
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterOperationAction(Statement, OperationKind.ExpressionStatement);
    }

    private static void Statement(OperationAnalysisContext context)
    {
        // a call's result dropped; an assignment keeps the property, to check later
        var dropped = ((IExpressionStatementOperation)context.Operation).Operation;
        if (dropped is IInvocationOperation
            && dropped.Type is INamedTypeSymbol { IsGenericType: true } type
            && Unchecked.Contains(type.Name)
            && type.ContainingNamespace is { Name: "Proptastic", ContainingNamespace.IsGlobalNamespace: true })
        {
            context.ReportDiagnostic(Diagnostic.Create(NeverChecked, dropped.Syntax.GetLocation(), type.Name));
        }
    }
}
