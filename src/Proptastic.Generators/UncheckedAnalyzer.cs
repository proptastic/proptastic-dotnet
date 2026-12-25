using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Proptastic.Generators;

/// <summary>
/// A property never checked, which runs nothing, so its test passes whatever the code does: a
/// chain from <c>ForAll(…)</c> that ends without <c>.Check(…)</c> as a statement of its own, or one
/// a test method returns, which xUnit runs as a test that passes. A warning, PT0013, naming the
/// property's type.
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
        "this {0} {1}, so it runs nothing and its test passes: end it with .Check(…)",
        "Proptastic.Usage",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: "https://github.com/proptastic/proptastic-dotnet#what-the-compiler-says");

    /// <summary>
    /// The attributes that make a method a test, by their class or one it derives from: xUnit's,
    /// NUnit's and MSTest's.
    /// </summary>
    private static readonly ImmutableHashSet<string> Tests = ImmutableHashSet.Create(
        "FactAttribute",
        "TheoryAttribute",
        "TestAttribute",
        "TestCaseAttribute",
        "TestCaseSourceAttribute",
        "TestMethodAttribute",
        "DataTestMethodAttribute");

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [NeverChecked];

    /// <inheritdoc />
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterOperationAction(Statement, OperationKind.ExpressionStatement);
        context.RegisterSymbolAction(Method, SymbolKind.Method);
    }

    private static void Method(SymbolAnalysisContext context)
    {
        var method = (IMethodSymbol)context.Symbol;
        if (Property(Awaited(method.ReturnType)) is { } type && method.GetAttributes().Any(IsTest))
        {
            context.ReportDiagnostic(
                Diagnostic.Create(NeverChecked, method.Locations.FirstOrDefault(), type.Name, "is returned by a test, never checked"));
        }
    }

    /// <summary>Whether <paramref name="attribute"/> makes its method a test: its class, or one it derives from, is a test framework's.</summary>
    private static bool IsTest(AttributeData attribute)
    {
        for (var type = attribute.AttributeClass; type is not null; type = type.BaseType)
        {
            if (Tests.Contains(type.Name))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// What <paramref name="type"/> gives when awaited, where it's a <c>Task</c>, <c>ValueTask</c> or
    /// F#'s <c>Async</c> of one, which a test framework awaits and drops; else itself.
    /// </summary>
    private static ITypeSymbol? Awaited(ITypeSymbol? type) =>
        type is INamedTypeSymbol { IsGenericType: true, TypeArguments.Length: 1 } wrapper
            && wrapper.Name is "Task" or "ValueTask" or "FSharpAsync"
            && wrapper.ContainingNamespace?.ToDisplayString() is "System.Threading.Tasks" or "Microsoft.FSharp.Control"
            ? wrapper.TypeArguments[0]
            : type;

    /// <summary><paramref name="type"/>, where it's a property not yet checked; else none.</summary>
    private static INamedTypeSymbol? Property(ITypeSymbol? type) =>
        type is INamedTypeSymbol { IsGenericType: true } named
            && Unchecked.Contains(named.Name)
            && named.ContainingNamespace is { Name: "Proptastic", ContainingNamespace.IsGlobalNamespace: true }
            ? named
            : null;

    private static void Statement(OperationAnalysisContext context)
    {
        // a call's result dropped; an assignment keeps the property, to check later
        var dropped = ((IExpressionStatementOperation)context.Operation).Operation;
        if (dropped is IInvocationOperation && Property(dropped.Type) is { } type)
        {
            context.ReportDiagnostic(Diagnostic.Create(NeverChecked, dropped.Syntax.GetLocation(), type.Name, "is built and dropped"));
        }
    }
}
