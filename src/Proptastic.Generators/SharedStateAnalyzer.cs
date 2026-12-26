using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Proptastic.Generators;

/// <summary>
/// A step that writes state every run shares, which no schedule resets: a local its lambda
/// captures, or a field of the class the lambda is written in. A step that records it answers
/// otherwise when the steps are taken again one at a time, so a run on threads fails, and one that
/// doesn't keeps what an earlier run left. A warning, PT0014, naming what it writes.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SharedStateAnalyzer : DiagnosticAnalyzer
{
    /// <summary>The methods of <c>Proptastic.Steps</c> whose lambdas are steps.</summary>
    private static readonly ImmutableHashSet<string> Adding = ImmutableHashSet.Create("Step", "StepAsync");

    internal static readonly DiagnosticDescriptor Shared = new(
        "PT0014",
        "A step writes state every run shares",
        "this step writes {0}, {1}, which every run shares and no schedule resets: keep it in the state Steps(() => …) makes",
        "Proptastic.Usage",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: "https://github.com/proptastic/proptastic-dotnet#what-the-compiler-says");

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Shared];

    /// <inheritdoc />
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterOperationAction(Added, OperationKind.Invocation);
    }

    private static void Added(OperationAnalysisContext context)
    {
        var invocation = (IInvocationOperation)context.Operation;
        if (!IsStep(invocation.TargetMethod))
        {
            return;
        }
        foreach (var argument in invocation.Arguments)
        {
            if (argument.Value is IDelegateCreationOperation { Target: IAnonymousFunctionOperation step })
            {
                foreach (var written in step.Descendants().Select(Written).Where(target => target is not null))
                {
                    Report(context, step, written!);
                }
            }
        }
    }

    /// <summary>Whether <paramref name="method"/> adds a step: <c>Step</c> or <c>StepAsync</c> of <c>Proptastic.Steps</c>.</summary>
    private static bool IsStep(IMethodSymbol method) =>
        Adding.Contains(method.Name)
            && method.ContainingType is { Name: "Steps", IsGenericType: true } type
            && type.ContainingNamespace is { Name: "Proptastic", ContainingNamespace.IsGlobalNamespace: true };

    /// <summary>What <paramref name="operation"/> writes: an assignment's, an increment's or a <c>ref</c> or <c>out</c> argument's target; else none.</summary>
    private static IOperation? Written(IOperation operation) => operation switch
    {
        IAssignmentOperation assignment => assignment.Target,
        IIncrementOrDecrementOperation increment => increment.Target,
        IArgumentOperation { Parameter.RefKind: RefKind.Ref or RefKind.Out } argument => argument.Value,
        _ => null,
    };

    /// <summary>Warns of <paramref name="target"/>, written by <paramref name="step"/>, where it's a local the step captures or a field of the class it's written in.</summary>
    private static void Report(OperationAnalysisContext context, IAnonymousFunctionOperation step, IOperation target)
    {
        var what = target switch
        {
            ILocalReferenceOperation local when Outside(local.Local, step) => (local.Local.Name, "a local it captures"),
            IParameterReferenceOperation parameter when Outside(parameter.Parameter, step) => (parameter.Parameter.Name, "a parameter it captures"),
            IFieldReferenceOperation field when OfTheClass(field.Field, context.ContainingSymbol) => (field.Field.Name, "a field of the test class"),
            _ => default((string, string)?),
        };
        if (what is var (name, kind))
        {
            context.ReportDiagnostic(Diagnostic.Create(Shared, target.Syntax.GetLocation(), name, kind));
        }
    }

    /// <summary>Whether <paramref name="symbol"/> is declared outside <paramref name="step"/>, so the step captures it.</summary>
    private static bool Outside(ISymbol symbol, IAnonymousFunctionOperation step) =>
        symbol.DeclaringSyntaxReferences.All(declared =>
            declared.SyntaxTree != step.Syntax.SyntaxTree || !step.Syntax.Span.Contains(declared.Span));

    /// <summary>Whether <paramref name="field"/> belongs to the class <paramref name="written"/> is in, or one it's nested in.</summary>
    private static bool OfTheClass(IFieldSymbol field, ISymbol written)
    {
        for (var type = written.ContainingType; type is not null; type = type.ContainingType)
        {
            if (SymbolEqualityComparer.Default.Equals(field.ContainingType, type))
            {
                return true;
            }
        }
        return false;
    }
}
