using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Proptastic.Shape;

/// <summary>
/// A method that doesn't fit a screen: a body longer than <c>proptastic_shape.max_method_lines</c>,
/// 25, counted as Java's Checkstyle MethodLength counts with <c>countEmpty</c> false. A line counts
/// when a token of the body is on it, from the opening brace to the closing one, both included, or
/// from <c>=&gt;</c> to the expression's end: blank lines, comments and directives don't, and a
/// string over several lines counts each, as a Java text block does, but where
/// <c>proptastic_shape.count_string_lines</c> is false, which counts only its first. PTS001.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class MethodLengthAnalyzer : DiagnosticAnalyzer
{
    internal static readonly DiagnosticDescriptor TooLong = new(
        "PTS001",
        "A method longer than a screen",
        "{0} is {1} lines long, past {2}: split it and name the pieces (AGENTS.md, rule 16)",
        "Proptastic.Shape",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [TooLong];

    /// <inheritdoc />
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(
            Measure,
            SyntaxKind.MethodDeclaration,
            SyntaxKind.ConstructorDeclaration,
            SyntaxKind.DestructorDeclaration,
            SyntaxKind.OperatorDeclaration,
            SyntaxKind.ConversionOperatorDeclaration,
            SyntaxKind.GetAccessorDeclaration,
            SyntaxKind.SetAccessorDeclaration,
            SyntaxKind.InitAccessorDeclaration,
            SyntaxKind.AddAccessorDeclaration,
            SyntaxKind.RemoveAccessorDeclaration,
            SyntaxKind.PropertyDeclaration,
            SyntaxKind.IndexerDeclaration);
    }

    private static void Measure(SyntaxNodeAnalysisContext context)
    {
        if (Body(context.Node) is not { } body)
        {
            return;
        }
        var limit = Limits.Of(
            context.Options, body.SyntaxTree, "proptastic_shape.max_method_lines", 25);
        var strings = Limits.Text(context.Options, body.SyntaxTree, "proptastic_shape.count_string_lines") != "false";
        var lines = Lines(body, strings);
        if (lines > limit)
        {
            var name = context.ContainingSymbol?.ToDisplayString(
                SymbolDisplayFormat.CSharpShortErrorMessageFormat) ?? "this method";
            context.ReportDiagnostic(
                Diagnostic.Create(TooLong, Where(context.Node), name, lines, limit));
        }
    }

    /// <summary>What's measured: a block, or an expression after <c>=&gt;</c>.</summary>
    private static SyntaxNode? Body(SyntaxNode declaration) => declaration switch
    {
        BaseMethodDeclarationSyntax method => (SyntaxNode?)method.Body ?? method.ExpressionBody,
        AccessorDeclarationSyntax accessor =>
            (SyntaxNode?)accessor.Body ?? accessor.ExpressionBody,
        PropertyDeclarationSyntax property => property.ExpressionBody,
        IndexerDeclarationSyntax indexer => indexer.ExpressionBody,
        _ => null,
    };

    /// <summary>
    /// The lines a token of the body is on, each once: a string's every line, or, where
    /// <paramref name="strings"/> is false, only the line it starts on.
    /// </summary>
    internal static int Lines(SyntaxNode body, bool strings = true)
    {
        var lines = new HashSet<int>();
        foreach (var token in body.DescendantTokens())
        {
            var span = body.SyntaxTree.GetLineSpan(token.Span);
            var last = strings || !Text(token) ? span.EndLinePosition.Line : span.StartLinePosition.Line;
            for (var line = span.StartLinePosition.Line; line <= last; line++)
            {
                lines.Add(line);
            }
        }
        return lines.Count;
    }

    /// <summary>Whether <paramref name="token"/> is a string's text, which can run over lines, or an interpolated one's end.</summary>
    private static bool Text(SyntaxToken token) =>
        token.IsKind(SyntaxKind.StringLiteralToken)
        || token.IsKind(SyntaxKind.MultiLineRawStringLiteralToken)
        || token.IsKind(SyntaxKind.InterpolatedStringTextToken)
        || token.IsKind(SyntaxKind.InterpolatedStringEndToken)
        || token.IsKind(SyntaxKind.InterpolatedRawStringEndToken);

    /// <summary>The declaration's name, or its first token where it has none.</summary>
    private static Location Where(SyntaxNode declaration) => declaration switch
    {
        MethodDeclarationSyntax method => method.Identifier.GetLocation(),
        ConstructorDeclarationSyntax constructor => constructor.Identifier.GetLocation(),
        PropertyDeclarationSyntax property => property.Identifier.GetLocation(),
        AccessorDeclarationSyntax accessor => accessor.Keyword.GetLocation(),
        _ => declaration.ChildTokens().First().GetLocation(),
    };
}
