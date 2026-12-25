using Microsoft.CodeAnalysis;

namespace Proptastic.Generators;

/// <summary>Why an interface, or one of its methods, can't be a step builder's: each a compile error.</summary>
internal static class Refusals
{
    private const string Category = "Proptastic.StepBuilder";

    private static DiagnosticDescriptor Error(string id, string title, string message) =>
        new(id, title, message, Category, DiagnosticSeverity.Error, isEnabledByDefault: true);

    internal static readonly DiagnosticDescriptor Generic = Error(
        "PT0001", "A generic interface", "[StepBuilder]'s interface can't be generic: {0}'s steps' arguments are typed");

    internal static readonly DiagnosticDescriptor NoSteps = Error(
        "PT0002", "No step", "{0} has no method without a body, so no step to take");

    internal static readonly DiagnosticDescriptor Overloaded = Error(
        "PT0003", "Overloaded", "two steps called {0}: a pin names a step by its name");

    internal static readonly DiagnosticDescriptor TakenName = Error(
        "PT0004", "A name taken", "a step can't be called {0}: {1}Steps has a method of that name already");

    internal static readonly DiagnosticDescriptor GenericStep = Error(
        "PT0005", "A generic step", "a step can't be generic: each argument is drawn from a typed domain");

    internal static readonly DiagnosticDescriptor TooMany = Error(
        "PT0006", "Too many arguments", "a step takes at most 6 arguments, as .Step(…) does: {0} takes {1}");

    internal static readonly DiagnosticDescriptor Passed = Error(
        "PT0007", "A parameter passed by reference", "a step's argument can't be {0}: each is drawn, and given as a value");

    internal static readonly DiagnosticDescriptor Nested = Error(
        "PT0008", "A nested interface", "[StepBuilder]'s interface goes in a namespace, not inside a type, so its steps' types can go beside it: {0}");

    internal static readonly DiagnosticDescriptor KeepsNothing = Error(
        "PT0009", "A handle kept from nothing", "[Handle(\"{0}\")] keeps what a step returns, and {1} returns nothing");

    internal static readonly DiagnosticDescriptor NotWord = Error(
        "PT0010", "A handles' name that isn't a word", "handles are named as a word a number can follow, such as \"account\": \"{0}\"");

    internal static readonly DiagnosticDescriptor StepsName = Error(
        "PT0011", "A handles' reference named as a step", "a step is called {0} too: the handles' reference, {0}(1), takes the step's name");

    internal static readonly DiagnosticDescriptor TwoTypes = Error(
        "PT0012", "Handles of two types", "the handles \"{0}\" hold {1} and {2}: give each name one type");
}
