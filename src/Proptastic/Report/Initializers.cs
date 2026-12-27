using System;
using System.Collections.Generic;
#if !NET
using System.Linq;
using Proptastic.Stateful;
#endif

namespace Proptastic.Report;

/// <summary>
/// A collection as C# writes it to pin it: a collection expression, <c>[1, 2]</c>, on .NET 10. On
/// .NET Standard 2.1, whose code Unity compiles as C# 9, which has no collection expression, an
/// array as an array creation, <c>new int[] { 1, 2 }</c>, and another collection as a collection
/// initializer of its own type, <c>new List&lt;int&gt; { 1, 2 }</c>, or <c>new List&lt;int&gt;()</c>
/// for none; and one of a type C# 9 can't make so, none.
/// </summary>
internal static class Initializers
{
    /// <summary>
    /// <paramref name="items"/>, written, as a collection of <paramref name="type"/>, the type
    /// that holds them; null where C# 9 has no form for that type.
    /// </summary>
    internal static Spelled? Collection(Type type, IReadOnlyList<Spelled> items)
    {
#if NET
        _ = type;
        return new Items("[", items, "]");
#else
        if (Made(type) is not { } made)
        {
            return null;
        }
        return items.Count == 0 ? new Text(made.Empty) : new Items($"new {made.Name} {{ ", items, " }");
#endif
    }

#if !NET
    /// <summary>
    /// How C# 9 makes a <paramref name="type"/>: a one-dimensional array, or a type with a public
    /// parameterless constructor and a public <c>Add</c> taking one item; null for any other.
    /// </summary>
    private static (string Name, string Empty)? Made(Type type)
    {
        if (type.IsArray)
        {
            return type.GetArrayRank() == 1 && type.GetElementType() is { } element
                ? (Types.Named(type), $"new {Types.Named(element)}[0]")
                : null;
        }
        var filled = type.GetConstructor(Type.EmptyTypes) is not null
            && type.GetMethods().Any(method => method.Name == "Add" && method.GetParameters().Length == 1);
        return filled ? (Types.Named(type), $"new {Types.Named(type)}()") : null;
    }
#endif
}
