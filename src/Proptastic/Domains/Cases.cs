using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;

namespace Proptastic;

/// <summary>
/// How many cases a domain of steps given as values draws, each a step to pick from as a stateful
/// property's default tries count them (decision 185). <c>Any</c> of a sum type counts its
/// concrete cases, <c>Elements</c> the distinct cases among its values, and <c>OneOf</c> what its
/// parts count; what puts a name, filter, edges or form on a domain counts what the domain does,
/// and every other domain is one.
/// </summary>
internal static class Cases
{
    private static readonly ConcurrentDictionary<Type, int> OfTypes = new();

    /// <summary>
    /// The concrete cases of <paramref name="type"/>: an enum's constants, or a C# sum type's
    /// records (decision 84), a nested sum type's counted by its own; one for any other type. F#'s
    /// <c>any</c> draws a union as a <c>OneOf</c> of its cases, which counts them.
    /// </summary>
    internal static int Of(Type type) => OfTypes.GetOrAdd(type, Counted);

    /// <summary>
    /// The distinct cases among <paramref name="values"/>: an F# union value's case, an enum's
    /// constant, or else the value's type, so a list of numbers or strings is one.
    /// </summary>
    internal static int Among<T>(IEnumerable<T> values) => Math.Max(1, values.Select(CaseOf).Distinct().Count());

    private static int Counted(Type type)
    {
        if (type.IsEnum)
        {
            return Math.Max(1, Enum.GetValues(type).Cast<object>().Distinct().Count());
        }
        var variants = ByType.Variants(type);
        return variants.Length == 0 ? 1 : variants.Sum(Of);
    }

    /// <summary>What tells <paramref name="value"/>'s case from another's.</summary>
    private static object CaseOf<T>(T value) => value switch
    {
        null => typeof(void),
        Enum constant => constant,
        _ when Union(value.GetType()) is { } union => (union, union.GetProperty("Tag")?.GetValue(value)),
        _ => value.GetType(),
    };

    /// <summary>The F# union <paramref name="type"/> is, or is a case of; null where it's none.</summary>
    private static Type? Union(Type type) =>
        Compiled(type, "SumType") ? type : type.BaseType is { } union && Compiled(union, "SumType") ? union : null;

    /// <summary>Whether F# compiled <paramref name="type"/> from the construct <paramref name="construct"/> names.</summary>
    private static bool Compiled(Type type, string construct) =>
        type.GetCustomAttributes(inherit: false).Any(attribute =>
            attribute.GetType().FullName == "Microsoft.FSharp.Core.CompilationMappingAttribute"
            && attribute.GetType().GetProperty("SourceConstructFlags")?.GetValue(attribute)?.ToString() == construct);
}
