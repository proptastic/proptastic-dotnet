using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Proptastic.Shape;

/// <summary>
/// A method with more parameters than <c>proptastic_shape.max_parameters</c>, 4, as Java's
/// Checkstyle ParameterNumber holds them: methods and local functions only, as a constructor's
/// parameters are its type's data, and never one that overrides or implements another, whose
/// parameters its base chose. A caller-information parameter, <c>[CallerMemberName]</c> and its
/// kin, isn't counted: the compiler writes it, never the caller. A type <c>proptastic_shape.parameters_exempt_types</c> names, the
/// fluent vocabulary's typed arities, is left out. PTS002.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ParameterCountAnalyzer : DiagnosticAnalyzer
{
    internal static readonly DiagnosticDescriptor TooMany = new(
        "PTS002",
        "A method with more parameters than a sentence holds",
        "{0} takes {1} parameters, past {2}: they're a type waiting to be named (AGENTS.md, rule 16)",
        "Proptastic.Shape",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    /// <summary>A type's name with its namespace and the types it's in, without type parameters.</summary>
    private static readonly SymbolDisplayFormat Named = new(
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces,
        genericsOptions: SymbolDisplayGenericsOptions.None);

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [TooMany];

    /// <inheritdoc />
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(
            Count, SyntaxKind.MethodDeclaration, SyntaxKind.LocalFunctionStatement);
    }

    private static void Count(SyntaxNodeAnalysisContext context)
    {
        if (context.SemanticModel.GetDeclaredSymbol(context.Node) is not IMethodSymbol method
            || Inherited(method)
            || Exempt(context, method.ContainingType))
        {
            return;
        }
        var limit = Limits.Of(
            context.Options, context.Node.SyntaxTree, "proptastic_shape.max_parameters", 4);
        var written = method.Parameters.Count(parameter => !parameter.GetAttributes().Any(CallerInfo));
        if (written > limit)
        {
            context.ReportDiagnostic(Diagnostic.Create(
                TooMany,
                method.Locations[0],
                method.ToDisplayString(SymbolDisplayFormat.CSharpShortErrorMessageFormat),
                written,
                limit));
        }
    }

    /// <summary>Whether the attribute has the compiler fill its parameter in: the caller's name, file, line or argument.</summary>
    private static bool CallerInfo(AttributeData attribute) =>
        attribute.AttributeClass is { } type
        && type.ContainingNamespace.ToDisplayString() == "System.Runtime.CompilerServices"
        && type.Name.StartsWith("Caller", StringComparison.Ordinal);

    /// <summary>Whether its parameters are another's: one it overrides or implements.</summary>
    private static bool Inherited(IMethodSymbol method) =>
        method.IsOverride
        || !method.ExplicitInterfaceImplementations.IsEmpty
        || method.ContainingType.AllInterfaces
            .SelectMany(contract => contract.GetMembers().OfType<IMethodSymbol>())
            .Any(member => SymbolEqualityComparer.Default.Equals(
                method.ContainingType.FindImplementationForInterfaceMember(member), method));

    /// <summary>Whether the setting names the type, or one it's in.</summary>
    private static bool Exempt(SyntaxNodeAnalysisContext context, INamedTypeSymbol? type)
    {
        var names = Limits.Text(
                context.Options, context.Node.SyntaxTree, "proptastic_shape.parameters_exempt_types")
            .Split(',')
            .Select(name => name.Trim())
            .ToImmutableHashSet(StringComparer.Ordinal);
        for (var holder = type; holder is not null; holder = holder.ContainingType)
        {
            if (names.Contains(holder.OriginalDefinition.ToDisplayString(Named)))
            {
                return true;
            }
        }
        return false;
    }
}
