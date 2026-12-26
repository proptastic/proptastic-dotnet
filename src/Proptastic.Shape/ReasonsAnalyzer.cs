using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace Proptastic.Shape;

/// <summary>
/// AGENTS.md's rule 7 in the library's own code: a null-forgiving <c>!</c>, or a
/// <c>#pragma warning disable</c>, says why in a <c>//</c> comment, at the end of its line or on
/// the line above it; a <c>!</c>'s may be above the statement or member that holds it.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ReasonsAnalyzer : DiagnosticAnalyzer
{
    /// <summary>PTR001: a <c>!</c> with no reason.</summary>
    public static readonly DiagnosticDescriptor Forgiven = new(
        "PTR001",
        "A null-forgiving ! says why",
        "this ! says null can't reach here without saying why: prove it, with a pattern, a guard or [NotNullWhen], or say why in a // comment above it",
        "Proptastic.Reasons",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    /// <summary>PTR002: a <c>#pragma warning disable</c> with no reason.</summary>
    public static readonly DiagnosticDescriptor Disabled = new(
        "PTR002",
        "A #pragma warning disable says why",
        "this #pragma warning disable doesn't say why the rule is wrong here: say so in a // comment above it, or after its codes",
        "Proptastic.Reasons",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Forgiven, Disabled);

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxTreeAction(Check);
    }

    private static void Check(SyntaxTreeAnalysisContext context)
    {
        var root = context.Tree.GetRoot(context.CancellationToken);
        foreach (var forgiving in root.DescendantNodes().OfType<PostfixUnaryExpressionSyntax>()
            .Where(node => node.IsKind(SyntaxKind.SuppressNullableWarningExpression)))
        {
            var token = forgiving.OperatorToken;
            if (!Said(root, token.Span) && !(Holder(forgiving) is { } holder && Above(root, holder.SpanStart)))
            {
                context.ReportDiagnostic(Diagnostic.Create(Forgiven, token.GetLocation()));
            }
        }
        foreach (var pragma in Disables(root))
        {
            if (!Commented(pragma) && !Above(root, pragma.SpanStart))
            {
                context.ReportDiagnostic(Diagnostic.Create(Disabled, pragma.GetLocation()));
            }
        }
    }

    /// <summary>Each <c>#pragma warning disable</c> in the file.</summary>
    private static IEnumerable<PragmaWarningDirectiveTriviaSyntax> Disables(SyntaxNode root) =>
        root.DescendantTrivia(descendIntoTrivia: true)
            .Select(trivia => trivia.GetStructure())
            .OfType<PragmaWarningDirectiveTriviaSyntax>()
            .Where(pragma => pragma.DisableOrRestoreKeyword.IsKind(SyntaxKind.DisableKeyword));

    /// <summary>Whether a comment follows the pragma's codes, on its line.</summary>
    private static bool Commented(PragmaWarningDirectiveTriviaSyntax pragma) =>
        pragma.DescendantTrivia(descendIntoTrivia: true).Any(trivia => trivia.IsKind(SyntaxKind.SingleLineCommentTrivia));

    /// <summary>The statement, or else the member, that holds <paramref name="node"/>.</summary>
    private static SyntaxNode? Holder(SyntaxNode node) =>
        node.Ancestors().FirstOrDefault(ancestor => ancestor is StatementSyntax or MemberDeclarationSyntax);

    /// <summary>Whether a comment ends the line of <paramref name="span"/>, after it, or fills the line above.</summary>
    private static bool Said(SyntaxNode root, TextSpan span)
    {
        var line = root.SyntaxTree.GetText().Lines.GetLineFromPosition(span.Start);
        var after = TextSpan.FromBounds(span.End, line.End);
        return root.DescendantTrivia(after, descendIntoTrivia: true).Any(trivia => trivia.IsKind(SyntaxKind.SingleLineCommentTrivia) && after.Contains(trivia.Span))
            || Above(root, span.Start);
    }

    /// <summary>Whether the line above the one <paramref name="position"/> is on is a <c>//</c> comment, not a doc comment.</summary>
    private static bool Above(SyntaxNode root, int position)
    {
        var lines = root.SyntaxTree.GetText().Lines;
        var number = lines.GetLineFromPosition(position).LineNumber;
        var above = number == 0 ? "" : lines[number - 1].ToString().TrimStart();
        return above.StartsWith("//", System.StringComparison.Ordinal) && !above.StartsWith("///", System.StringComparison.Ordinal);
    }
}
