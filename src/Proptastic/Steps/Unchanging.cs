using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Text;

namespace Proptastic.Stateful;

/// <summary>
/// Whether a value of a type can't change once made, so its text spelled later is its text as
/// drawn: an F# union or record, a C# record of init-only members, a string or a number. Anything
/// else a step could change as it's taken, so a step's event spells it as drawn.
/// </summary>
internal static class Unchanging
{
    /// <summary>Types whose fields are kept from reflection, or whose own are mutable, but whose values never change.</summary>
    private static readonly HashSet<Type> Known =
    [
        typeof(string), typeof(decimal), typeof(BigInteger), typeof(Rune), typeof(DateTime), typeof(DateTimeOffset),
        typeof(DateOnly), typeof(TimeOnly), typeof(TimeSpan), typeof(Guid), typeof(Uri), typeof(Type),
    ];

    /// <summary>
    /// Collections that never change, but whose fields say they could: an F# list builds its tail
    /// in place before anyone sees it. Each holds values that don't change if its items don't.
    /// </summary>
    private static readonly HashSet<string> Collections =
    [
        "Microsoft.FSharp.Collections.FSharpList`1", "Microsoft.FSharp.Collections.FSharpMap`2", "Microsoft.FSharp.Collections.FSharpSet`1",
        "System.Collections.Immutable.ImmutableArray`1", "System.Collections.Immutable.ImmutableList`1",
        "System.Collections.Immutable.ImmutableDictionary`2", "System.Collections.Immutable.ImmutableHashSet`1",
        "System.Collections.Immutable.ImmutableSortedDictionary`2", "System.Collections.Immutable.ImmutableSortedSet`1",
    ];

    private static readonly ConcurrentDictionary<Type, bool> Found = new();

    /// <summary>Whether <paramref name="type"/>'s values never change once made: every field it holds read-only, of a type whose values don't either.</summary>
    internal static bool Is(Type type) => Found.GetOrAdd(type, held => Holds(held, []));

    /// <summary>Whether <paramref name="type"/>'s values never change, taking those in <paramref name="seen"/>, being asked already, to not change either.</summary>
    private static bool Holds(Type type, HashSet<Type> seen)
    {
        if (type.IsPrimitive || type.IsEnum || Known.Contains(type) || !seen.Add(type))
        {
            return true;
        }
        if (Collection(type))
        {
            return type.GetGenericArguments().All(argument => Holds(argument, seen));
        }
        var kept = Compiled(type, "RecordType") ? type.GetProperties().All(property => property.SetMethod is null) : Fields(type).All(field => field.IsInitOnly);
        return Whole(type) && kept && Fields(type).All(field => Holds(field.FieldType, seen));
    }

    /// <summary>Whether <paramref name="type"/> is one of the <see cref="Collections"/> that never change.</summary>
    private static bool Collection(Type type) =>
        type.IsGenericType && Collections.Contains(type.GetGenericTypeDefinition().FullName ?? "");

    /// <summary>
    /// Whether a value of <paramref name="type"/> is one whose fields say all it holds: not an
    /// array, nor of a type a mutable one could derive from, but a struct, a sealed class or an F#
    /// union's base.
    /// </summary>
    private static bool Whole(Type type) =>
        !type.IsArray && !type.IsPointer && !type.IsInterface && type != typeof(object)
        && (type.IsValueType || type.IsSealed || Closed(type));

    /// <summary>Whether <paramref name="type"/>'s subtypes are all the compiler's: an F# union's base, or one of its cases, whose classes it generates.</summary>
    private static bool Closed(Type type) => Compiled(type, "SumType") || (type.BaseType is { } union && Compiled(union, "SumType"));

    /// <summary>
    /// Whether F# compiled <paramref name="type"/> from the construct <paramref name="construct"/>
    /// names: <c>SumType</c>, a union; <c>RecordType</c>, a record, whose fields it never marks
    /// read-only, but whose properties it gives a setter only where a field is <c>mutable</c>.
    /// </summary>
    private static bool Compiled(Type type, string construct) =>
        type.GetCustomAttributes(inherit: false).Any(attribute =>
            attribute.GetType().FullName == "Microsoft.FSharp.Core.CompilationMappingAttribute"
            && attribute.GetType().GetProperty("SourceConstructFlags")?.GetValue(attribute)?.ToString() == construct);

    /// <summary>Every instance field <paramref name="type"/> holds, its base types' too.</summary>
    private static IEnumerable<FieldInfo> Fields(Type type)
    {
        for (var at = type; at is not null && at != typeof(object) && at != typeof(ValueType); at = at.BaseType)
        {
            foreach (var field in at.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                yield return field;
            }
        }
    }
}
