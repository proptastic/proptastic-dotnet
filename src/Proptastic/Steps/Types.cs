using System;
using System.Collections.Generic;
using System.Linq;

namespace Proptastic.Stateful;

/// <summary>Types as C# writes them, <c>long</c>, <c>List&lt;string&gt;</c>, <c>int[]</c>, for what a step's mistake says and a pin makes.</summary>
internal static class Types
{
    private static readonly Dictionary<Type, string> Keywords = new()
    {
        [typeof(bool)] = "bool",
        [typeof(byte)] = "byte",
        [typeof(sbyte)] = "sbyte",
        [typeof(short)] = "short",
        [typeof(ushort)] = "ushort",
        [typeof(int)] = "int",
        [typeof(uint)] = "uint",
        [typeof(long)] = "long",
        [typeof(ulong)] = "ulong",
        [typeof(float)] = "float",
        [typeof(double)] = "double",
        [typeof(decimal)] = "decimal",
        [typeof(char)] = "char",
        [typeof(string)] = "string",
        [typeof(object)] = "object",
    };

    /// <summary><paramref name="type"/> as C# writes it.</summary>
    internal static string Named(Type type)
    {
        if (Keywords.TryGetValue(type, out var keyword))
        {
            return keyword;
        }
        if (Nullable.GetUnderlyingType(type) is { } inner)
        {
            return Named(inner) + "?";
        }
        if (type.IsArray && type.GetElementType() is { } element)
        {
            return $"{Named(element)}[{new string(',', type.GetArrayRank() - 1)}]";
        }
        if (!type.IsGenericType)
        {
            return type.Name;
        }
        var name = type.Name[..type.Name.IndexOf('`', StringComparison.Ordinal)];
        return $"{name}<{string.Join(", ", type.GetGenericArguments().Select(Named))}>";
    }
}

/// <summary>
/// What <c>FromState</c> drew where the domain the state gave has no values: the step fails,
/// saying why. It has no source form, so a pin falls back on the seed.
/// </summary>
internal sealed class Empty(string reason) : Exception(reason)
{
    /// <summary>How a failure shows it in the step's place.</summary>
    public override string ToString() => "…";
}
