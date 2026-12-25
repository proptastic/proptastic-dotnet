using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Proptastic.Report;

/// <summary>
/// A value as a failure prints it, and as C# writes it to pin it: the same text where C# has a
/// literal for it, so the counterexample reads as the code that makes it.
/// </summary>
internal static class Shown
{
    /// <summary>Whether whole numbers are shown in decimal as they are, never named from a bound or in hex: as an event's values hold them.</summary>
    [ThreadStatic]
    private static bool inDecimal;

    /// <summary>The forms <c>WrittenAs(…)</c> said for the input being written, by type; null when none was noted.</summary>
    [ThreadStatic]
    private static ILookup<Type, Note>? noted;

    /// <summary>
    /// <paramref name="values"/> as C# writes them, each value <paramref name="notes"/> says the
    /// form of written as that form says: null for any with no literal.
    /// </summary>
    internal static List<Spelled?> Written(IReadOnlyList<object?> values, IReadOnlyList<Note> notes)
    {
        noted = notes.ToLookup(note => note.Kind);
        try
        {
            return [.. values.Select(Written)];
        }
        finally
        {
            noted = null;
        }
    }

    /// <summary>
    /// <paramref name="value"/> as a failure prints it, but every whole number in decimal, as it
    /// is (decision 188): <c>2147483647</c> for <c>int.MaxValue</c>, as an event's values hold it.
    /// </summary>
    internal static string Decimal(object? value)
    {
        inDecimal = true;
        try
        {
            return Of(value).Flat;
        }
        finally
        {
            inDecimal = false;
        }
    }

    /// <summary><paramref name="value"/> as a failure prints it.</summary>
    internal static Spelled Of(object? value) => value is null
        ? (inDecimal ? null : Dialect.Current?.Null()) ?? new Text("null")
        : (inDecimal ? null : Dialect.Current?.Of(value)) ?? InCSharp(value);

    /// <summary><paramref name="value"/> as C#'s rules print it.</summary>
    private static Spelled InCSharp(object value) => value switch
    {
        _ when Spelling.For(value) is { } spelling => inDecimal ? spelling.Decimal(value) : spelling.Of(value),
        string text => new Text(Escaping.Quoted(text)),
        bool flag => new Text(flag ? "true" : "false"),
        double number => new Text(Floating.Shown(number)),
        float number => new Text(Floating.Shown(number)),
        _ when WholeNumbers.Of(value) is var (shown, _) => new Text(inDecimal ? Convert.ToString(value, CultureInfo.InvariantCulture)! : shown),
        ITuple tuple => new Items("(", [.. Elements(tuple).Select(Of)], ")"),
        IDictionary map => new Items("{", [.. Entries(map).Select(entry => new Field(Of(entry.Key).Flat + ": ", Of(entry.Value)))], "}"),
        IEnumerable items when value.GetType().IsArray || IsCollection(value) => new Items("[", [.. Ordered(items, value).Select(Of)], "]"),
        _ when IsRecord(value.GetType()) => Record(value),
        _ => new Text(Escaping.Visible(Convert.ToString(value, CultureInfo.InvariantCulture) ?? "")),
    };

    /// <summary><paramref name="value"/> as C#, or the run's <see cref="Dialect"/>, writes it, or null where it has no literal this knows.</summary>
    internal static Spelled? Written(object? value) => value switch
    {
        null => Dialect.Current?.Null() ?? new Text("null"),
        _ when Noted(value) is { } note => note.Source is { } source ? new Text(source) : null,
        _ when Dialect.Current is { } dialect && dialect.Writes(value, out var spoken) => spoken,
        _ when Spelling.For(value) is { } spelling => spelling.Written(value),
        string text => new Text(Escaping.Pinned(text)),
        bool => Of(value),
        double number => new Text(Floating.Written(number)),
        float number => new Text(Floating.Written(number)),
        _ when WholeNumbers.Of(value) is var (_, source) => new Text(source),
        ITuple tuple => All(Elements(tuple)) is { } items ? new Items("(", items, ")") : null,
        IDictionary map => Map(map),
        IEnumerable items when value.GetType().IsArray || IsCollection(value) =>
            All(Ordered(items, value)) is { } each ? new Items("[", each, "]") : null,
        _ when IsRecord(value.GetType()) => Constructed(value),
        _ => null,
    };

    /// <summary>The form noted for <paramref name="value"/>, the first of its type shown as it is; null when there's none.</summary>
    private static Note? Noted(object value)
    {
        if (noted is null || !noted.Contains(value.GetType()))
        {
            return null;
        }
        var shown = Of(value).Flat;
        return noted[value.GetType()].FirstOrDefault(note => note.Shown == shown);
    }

    private static IEnumerable<object?> Elements(ITuple tuple) => Enumerable.Range(0, tuple.Length).Select(place => tuple[place]);

    private static IEnumerable<DictionaryEntry> Entries(IDictionary map) =>
        map.Keys.Cast<object>().Order(Comparer<object>.Default).Select(key => new DictionaryEntry(key, map[key]));

    /// <summary>A set's items in order, so the same set prints the same however it was filled; a list's as they are.</summary>
    private static IEnumerable<object?> Ordered(IEnumerable items, object value) =>
        IsSet(value) ? items.Cast<object?>().Order(Comparer<object?>.Default) : items.Cast<object?>();

    private static bool IsCollection(object value) =>
        value.GetType().GetInterfaces().Any(face => face.IsGenericType
            && (face.GetGenericTypeDefinition() == typeof(IList<>) || face.GetGenericTypeDefinition() == typeof(ISet<>)
                || face.GetGenericTypeDefinition() == typeof(IReadOnlyCollection<>)));

    private static bool IsSet(object value) =>
        value.GetType().GetInterfaces().Any(face => face.IsGenericType && face.GetGenericTypeDefinition() == typeof(ISet<>));

    /// <summary>Whether <paramref name="type"/> is a record: the compiler gives each a clone method of this name.</summary>
    private static bool IsRecord(Type type) => type.GetMethod("<Clone>$") is not null;

    private static IEnumerable<PropertyInfo> Members(object value) =>
        value.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(member => member.GetIndexParameters().Length == 0 && member.Name != "EqualityContract");

    /// <summary>A record as C# prints one: <c>Point { X = 1, Y = 2 }</c>.</summary>
    private static Items Record(object value) =>
        new(value.GetType().Name + " { ", [.. Members(value).Select(member => new Field(member.Name + " = ", Of(member.GetValue(value))))], " }");

    /// <summary>
    /// A positional record as its constructor makes it: <c>new Point(1, 2)</c>. The constructor is
    /// the one whose parameters are properties, by name and type, and that sets every property that
    /// can be set; a computed property, which can't, isn't part of it.
    /// </summary>
    private static Items? Constructed(object value)
    {
        var members = Members(value).ToDictionary(member => member.Name, StringComparer.Ordinal);
        var made = value.GetType().GetConstructors().FirstOrDefault(made => Sets(made, members));
        return made is not null && All(made.GetParameters().Select(parameter => members[parameter.Name!].GetValue(value))) is { } fields
            ? new Items($"new {value.GetType().Name}(", fields, ")")
            : null;
    }

    /// <summary>Whether <paramref name="made"/> takes each of <paramref name="members"/> that can be set, and nothing else.</summary>
    private static bool Sets(ConstructorInfo made, Dictionary<string, PropertyInfo> members)
    {
        var parameters = made.GetParameters();
        var taken = parameters.All(parameter => parameter.Name is { } name && members.TryGetValue(name, out var member)
            && member.PropertyType == parameter.ParameterType);
        return taken && members.Values.Where(member => member.CanWrite)
            .All(member => parameters.Any(parameter => parameter.Name == member.Name));
    }

    /// <summary>A map as a target-typed initializer: <c>new() { [1] = "a" }</c>.</summary>
    private static Spelled? Map(IDictionary map)
    {
        var entries = Entries(map).Select(entry => (Key: Written(entry.Key), Value: Written(entry.Value))).ToList();
        if (entries.Any(entry => entry.Key is null || entry.Value is null))
        {
            return null;
        }
        return entries.Count == 0
            ? new Text("new()")
            : new Items("new() { ", [.. entries.Select(entry => new Field($"[{entry.Key!.Flat}] = ", entry.Value!))], " }");
    }

    private static List<Spelled>? All(IEnumerable<object?> values)
    {
        var written = values.Select(Written).ToList();
        return written.Any(each => each is null) ? null : [.. written.Select(each => each!)];
    }
}
