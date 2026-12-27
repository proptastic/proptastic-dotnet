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
        // Convert.ToString gives null only for null, and a whole number isn't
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
            All(Ordered(items, value)) is { } each ? Initializers.Collection(value.GetType(), each) : null,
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

    /// <summary>A record's public properties and fields, in the order they're declared, a base type's first, as C# prints them.</summary>
    private static IEnumerable<MemberInfo> Members(Type type) =>
        DeclaredOrder.Of(type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(member => member.GetIndexParameters().Length == 0 && member.Name != "EqualityContract")
            .Cast<MemberInfo>()
            .Concat(type.GetFields(BindingFlags.Public | BindingFlags.Instance)));

    private static object? Read(MemberInfo member, object value) =>
        member is PropertyInfo property ? property.GetValue(value) : ((FieldInfo)member).GetValue(value);

    private static Type Held(MemberInfo member) => member is PropertyInfo property ? property.PropertyType : ((FieldInfo)member).FieldType;

    /// <summary>A record as C# prints one: <c>Point { X = 1, Y = 2 }</c>.</summary>
    private static Items Record(object value) =>
        new(value.GetType().Name + " { ", [.. Members(value.GetType()).Select(member => new Field(member.Name + " = ", Of(Read(member, value))))], " }");

    /// <summary>
    /// A record as its constructor makes it, <c>new Point(1, 2)</c>, and an object initializer
    /// sets the rest, <c>new Saved { Name = "", Level = 0 }</c>: each of its members that can be
    /// set and the constructor doesn't take, and each <c>required</c> one unless the constructor
    /// says it sets them. The constructor is the one with the most parameters, each a member by
    /// name and type, that leaves no member set only privately; a computed property, which can't
    /// be set, isn't part of it.
    /// </summary>
    private static Spelled? Constructed(object value)
    {
        var type = value.GetType();
        var members = Members(type).ToDictionary(member => member.Name, StringComparer.Ordinal);
        var made = Recipes(type, members).FirstOrDefault(recipe => recipe.Initialized is not null);
        if (made.Initialized is null)
        {
            return null;
        }
        // Recipes took only constructors whose every parameter names one of the members
        var arguments = All(made.Parameters.Select(parameter => Read(members[parameter.Name!], value)));
        var initialized = All(made.Initialized.Select(member => Read(member, value)));
        if (arguments is null || initialized is null)
        {
            return null;
        }
        List<Field> fields = [.. made.Initialized.Zip(initialized, (member, written) => new Field(member.Name + " = ", written))];
        return Dialect.Current?.Made(type.Name, arguments, fields) ?? Made(type.Name, arguments, fields);
    }

    /// <summary>C#'s <c>new T(…)</c>, <c>new T { … }</c> or <c>new T(…) { … }</c>.</summary>
    private static Spelled Made(string type, List<Spelled> arguments, List<Field> fields)
    {
        if (fields.Count == 0)
        {
            return new Items($"new {type}(", arguments, ")");
        }
        var initializer = new Items("{ ", fields, " }");
        return arguments.Count == 0
            ? initializer with { Open = $"new {type} {{ " }
            : new Initialized(new Items($"new {type}(", arguments, ")"), initializer);
    }

    /// <summary>A way to make a record: a constructor's parameters, and the members an initializer sets, null where it can't set one it must.</summary>
    private readonly record struct Recipe(ParameterInfo[] Parameters, List<MemberInfo>? Initialized);

    /// <summary>
    /// The ways to make <paramref name="type"/>, the constructor with the most parameters first:
    /// each public one whose parameters are its members by name and type, and a struct's default.
    /// </summary>
    private static IEnumerable<Recipe> Recipes(Type type, Dictionary<string, MemberInfo> members)
    {
        var constructors = type.GetConstructors()
            .Where(made => made.GetParameters().All(parameter => parameter.Name is { } name && members.TryGetValue(name, out var member)
                && Held(member) == parameter.ParameterType))
            .OrderByDescending(made => made.GetParameters().Length)
            .Select(made => new Recipe(made.GetParameters(), Initialized(members.Values, made)));
        return type.IsValueType ? constructors.Append(new Recipe([], Initialized(members.Values, null))) : constructors;
    }

    /// <summary>
    /// The members an initializer sets after <paramref name="made"/>, the constructor, or a
    /// struct's default where it's null; null where one of them can't be set publicly.
    /// </summary>
    private static List<MemberInfo>? Initialized(IEnumerable<MemberInfo> members, ConstructorInfo? made)
    {
        var taken = made?.GetParameters().Select(parameter => parameter.Name).ToHashSet(StringComparer.Ordinal) ?? [];
        var setsRequired = made is not null && RequiredMembers.SetBy(made);
        var initialized = members
            .Where(member => Settable(member) is not null
                && (!taken.Contains(member.Name) || (RequiredMembers.Is(member) && !setsRequired)))
            .ToList();
        return initialized.All(member => Settable(member) == true) ? initialized : null;
    }

    /// <summary>Whether <paramref name="member"/> can be set publicly, by its <c>set</c> or <c>init</c>; null where it can't be set at all.</summary>
    private static bool? Settable(MemberInfo member) => member switch
    {
        PropertyInfo property => property.SetMethod is { } setter ? setter.IsPublic : null,
        FieldInfo field => field.IsInitOnly || field.IsLiteral ? null : true,
        _ => null,
    };

    /// <summary>A map as a target-typed initializer: <c>new() { [1] = "a" }</c>.</summary>
    private static Spelled? Map(IDictionary map)
    {
        var entries = Entries(map).Select(entry => (Key: Written(entry.Key), Value: Written(entry.Value))).ToList();
        var fields = NonNull.All(entries.Select(entry =>
            entry is ({ } key, { } written) ? new Field($"[{key.Flat}] = ", written) : null));
        if (fields is null)
        {
            return null;
        }
        return fields.Count == 0 ? new Text("new()") : new Items("new() { ", fields, " }");
    }

    private static List<Spelled>? All(IEnumerable<object?> values)
    {
        return NonNull.All(values.Select(Written).ToList());
    }
}
