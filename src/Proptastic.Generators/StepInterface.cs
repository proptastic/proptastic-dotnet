using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Proptastic.Generators;

/// <summary>One parameter of a step: its name as C# writes it, its type, and the handles it's drawn from, if any.</summary>
internal sealed class StepParameter(string name, string type, string? handle)
{
    internal string Name => name;

    internal string Type => type;

    internal string? Handle => handle;
}

/// <summary>One step: the method's name, the handles it keeps what it returns as, if any, its parameters, and whether it returns a task to await.</summary>
internal sealed class StepMethod(string name, string? keeps, IReadOnlyList<StepParameter> parameters, bool awaits)
{
    internal string Name => name;

    internal bool Awaits => awaits;

    internal string? Keeps => keeps;

    internal IReadOnlyList<StepParameter> Parameters => parameters;
}

/// <summary>
/// An interface marked <c>[StepBuilder]</c> as the step builder reads it: where its types go, its
/// steps and its handles, or why it can't be one.
/// </summary>
internal sealed class StepInterface
{
    /// <summary>The names <c>&lt;Name&gt;Steps</c> has methods of already.</summary>
    private static readonly HashSet<string> Taken = ["Steps", "Step", "StepAsync", "When", "Invariant"];

    private static readonly Regex Word = new("^[A-Za-z](?:[A-Za-z0-9_]*[A-Za-z_])?$");

    private static readonly SymbolDisplayFormat Qualified = SymbolDisplayFormat.FullyQualifiedFormat
        .AddMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    private StepInterface()
    {
    }

    internal List<Diagnostic> Refused { get; } = [];

    /// <summary>The namespace the types go in; null for the global one.</summary>
    internal string? Namespace { get; private set; }

    /// <summary><c>public</c> or <c>internal</c>, as the interface is.</summary>
    internal string Access { get; private set; } = "public";

    /// <summary>The interface as code names it anywhere: <c>global::Bank.IBanking</c>.</summary>
    internal string Interface { get; private set; } = "";

    /// <summary>The name the types are named for: <c>Banking</c> for <c>IBanking</c>.</summary>
    internal string Name { get; private set; } = "";

    internal List<StepMethod> Steps { get; } = [];

    /// <summary>Each handles' name, and the type its handles hold, in the order met.</summary>
    internal List<KeyValuePair<string, string>> Handles { get; } = [];

    internal string HintName => (Namespace is null ? "" : Namespace + ".") + Name + "Steps.g.cs";

    /// <summary>The pins' type, as a <c>using static</c> names it: <c>Bank.BankingStep</c>.</summary>
    internal string Owner => (Namespace is null ? "" : Namespace + ".") + Name + "Step";

    /// <summary><paramref name="marked"/> read, its steps and handles, or why it can't be a step builder's.</summary>
    internal static StepInterface Read(INamedTypeSymbol marked)
    {
        var read = Declared(marked);
        var at = marked.Locations.FirstOrDefault();
        if (marked.ContainingType is not null)
        {
            read.Refuse(Refusals.Nested, at, marked.Name);
        }
        if (marked.IsGenericType)
        {
            read.Refuse(Refusals.Generic, at, marked.Name);
        }
        var methods = Abstract(marked);
        if (methods.Count == 0)
        {
            read.Refuse(Refusals.NoSteps, at, marked.Name);
        }
        foreach (var method in methods)
        {
            read.Add(method, methods);
        }
        read.CheckReferences();
        return read;
    }

    /// <summary><paramref name="marked"/>'s names and access, its steps and handles not yet read.</summary>
    private static StepInterface Declared(INamedTypeSymbol marked) => new()
    {
        Namespace = marked.ContainingNamespace.IsGlobalNamespace ? null : marked.ContainingNamespace.ToDisplayString(),
        Access = marked.DeclaredAccessibility == Accessibility.Public ? "public" : "internal",
        Interface = marked.ToDisplayString(Qualified),
        Name = Named(marked.Name),
    };

    /// <summary><paramref name="marked"/>'s abstract methods, its steps, static ones aside.</summary>
    private static List<IMethodSymbol> Abstract(INamedTypeSymbol marked) =>
        marked.GetMembers().OfType<IMethodSymbol>()
            .Where(method => method.MethodKind == MethodKind.Ordinary && method.IsAbstract && !method.IsStatic).ToList();

    /// <summary><c>Banking</c> for <c>IBanking</c>: an interface's name without C#'s <c>I</c>.</summary>
    private static string Named(string name) =>
        name.Length > 1 && name[0] == 'I' && char.IsUpper(name[1]) ? name.Substring(1) : name;

    private void Refuse(DiagnosticDescriptor why, Location? at, params object[] said) =>
        Refused.Add(Diagnostic.Create(why, at, said));

    /// <summary>Reads <paramref name="method"/> as a step, refusing what can't be one.</summary>
    private void Add(IMethodSymbol method, List<IMethodSymbol> methods)
    {
        var at = method.Locations.FirstOrDefault();
        if (methods.Count(other => other.Name == method.Name) > 1 && methods.First(other => other.Name == method.Name).Equals(method, SymbolEqualityComparer.Default))
        {
            Refuse(Refusals.Overloaded, at, method.Name);
        }
        if (Taken.Contains(method.Name))
        {
            Refuse(Refusals.TakenName, at, method.Name, Name);
        }
        if (method.IsGenericMethod)
        {
            Refuse(Refusals.GenericStep, at);
        }
        if (method.Parameters.Length > 6)
        {
            Refuse(Refusals.TooMany, at, method.Name, method.Parameters.Length);
        }
        var parameters = method.Parameters.Select(parameter => Parameter(parameter, at)).ToList();
        Steps.Add(new StepMethod(method.Name, Keeps(method, at), parameters, IsTask(method.ReturnType)));
    }

    /// <summary>The handles <paramref name="method"/> keeps what it returns as, where <c>[Handle]</c> marks it.</summary>
    private string? Keeps(IMethodSymbol method, Location? at)
    {
        var name = HandleOf(method.GetAttributes().Concat(method.GetReturnTypeAttributes()));
        if (name is null)
        {
            return null;
        }
        var returned = IsTask(method.ReturnType) ? Result(method.ReturnType) : method.ReturnType;
        if (method.ReturnsVoid || returned is null)
        {
            Refuse(Refusals.KeepsNothing, at, name, method.Name);
            return null;
        }
        return Handled(name, returned, at);
    }

    /// <summary>Whether <paramref name="type"/> is a task the step awaits: <c>Task</c>, <c>ValueTask</c>, or either of a result.</summary>
    private static bool IsTask(ITypeSymbol type) =>
        type is INamedTypeSymbol { Name: "Task" or "ValueTask", TypeArguments.Length: <= 1 } named
        && named.ContainingNamespace?.ToDisplayString() == "System.Threading.Tasks";

    /// <summary>What the task <paramref name="type"/> gives once awaited: none for a <c>Task</c> or <c>ValueTask</c> of no result.</summary>
    private static ITypeSymbol? Result(ITypeSymbol type) => ((INamedTypeSymbol)type).TypeArguments.FirstOrDefault();

    private StepParameter Parameter(IParameterSymbol parameter, Location? at)
    {
        if (parameter.RefKind != RefKind.None || parameter.IsParams)
        {
            Refuse(Refusals.Passed, parameter.Locations.FirstOrDefault() ?? at, parameter.IsParams ? "params" : parameter.RefKind.ToString().ToLowerInvariant());
        }
        var handle = HandleOf(parameter.GetAttributes());
        var name = SyntaxFacts.GetKeywordKind(parameter.Name) == SyntaxKind.None ? parameter.Name : "@" + parameter.Name;
        var type = parameter.Type.ToDisplayString(Qualified);
        return new StepParameter(name, type, handle is null ? null : Handled(handle, parameter.Type, at));
    }

    /// <summary>The handles named <paramref name="name"/>, holding <paramref name="type"/>; refused where the name isn't a word, or holds another type too.</summary>
    private string Handled(string name, ITypeSymbol type, Location? at)
    {
        if (!Word.IsMatch(name))
        {
            Refuse(Refusals.NotWord, at, name);
        }
        var held = type.ToDisplayString(Qualified);
        var before = Handles.FirstOrDefault(handles => handles.Key == name);
        if (before.Key is null)
        {
            Handles.Add(new KeyValuePair<string, string>(name, held));
        }
        else if (before.Value != held)
        {
            Refuse(Refusals.TwoTypes, at, name, before.Value, held);
        }
        return name;
    }

    /// <summary>Refuses a handles' reference, <c>Account</c>, that a step's name takes.</summary>
    private void CheckReferences()
    {
        foreach (var handles in Handles.Where(handles => Steps.Any(step => step.Name == StepSources.Reference(handles.Key))))
        {
            Refuse(Refusals.StepsName, null, StepSources.Reference(handles.Key));
        }
    }

    /// <summary>The name a <c>[Handle("…")]</c> among <paramref name="attributes"/> gives; null with none.</summary>
    private static string? HandleOf(IEnumerable<AttributeData> attributes) =>
        attributes.FirstOrDefault(attribute => attribute.AttributeClass?.ToDisplayString() == "Proptastic.HandleAttribute")?
            .ConstructorArguments.FirstOrDefault().Value as string;
}
