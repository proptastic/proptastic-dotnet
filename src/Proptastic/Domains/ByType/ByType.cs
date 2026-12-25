using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Proptastic;

/// <summary>
/// <c>Any&lt;T&gt;()</c>'s domain, found from the type by reflection (decision 84): scalars from
/// their words, enums, positional records property by property, nullable types as optionals, and
/// arrays, lists, sets and dictionaries from their element types.
/// </summary>
/// <remarks>
/// A type may reach itself, as <c>record Node(int Value, List&lt;Node&gt; Children)</c> does: it is
/// then drawn through a back reference, which counts how deep the draw is. Past <see cref="Deep"/>
/// levels a collection of it draws a quarter as many at each level, and a sum type only its
/// variants that don't hold it, so every draw ends. A record that holds itself with no way to stop
/// is refused.
/// </remarks>
internal sealed class ByType
{
    /// <summary>How deep a recursive draw goes before its collections shorten no further.</summary>
    internal const int Deep = 4;

    private static readonly Type[] ListTypes =
        [typeof(List<>), typeof(IList<>), typeof(IReadOnlyList<>), typeof(ICollection<>), typeof(IReadOnlyCollection<>), typeof(IEnumerable<>)];

    private static readonly Type[] SetTypes = [typeof(HashSet<>), typeof(ISet<>), typeof(IReadOnlySet<>)];

    private static readonly Type[] MapTypes = [typeof(Dictionary<,>), typeof(IDictionary<,>), typeof(IReadOnlyDictionary<,>)];

    /// <summary>The types being made, outermost first: one met again is drawn through a back reference.</summary>
    private readonly Dictionary<Type, BackReference> making = [];

    /// <summary>How many back references each source's draw is inside.</summary>
    private readonly ConditionalWeakTable<Source, StrongBox<int>> depths = [];

    /// <summary>Each record's properties given their own domains, by name.</summary>
    private readonly IReadOnlyDictionary<Type, IReadOnlyDictionary<string, Domain<object?>>> overrides;

    /// <summary>The overrides a property was drawn from, as <c>Record.Property</c>.</summary>
    private readonly HashSet<string> used = [];

    /// <summary>Whether a back reference was handed out while making the domain in hand.</summary>
    private bool reachedBack;


    private ByType(IReadOnlyDictionary<Type, IReadOnlyDictionary<string, Domain<object?>>> overrides) => this.overrides = overrides;

    /// <summary><paramref name="type"/>'s domain with <paramref name="overrides"/>, or the refusal saying why it can't be drawn.</summary>
    internal static (Domain<object?>? Made, string? Refusal) Of(Type type, IReadOnlyDictionary<Type, IReadOnlyDictionary<string, Domain<object?>>> overrides)
    {
        var byType = new ByType(overrides);
        try
        {
            var made = byType.Domain(type);
            var unused = overrides.SelectMany(record => record.Value.Keys.Select(name => $"{record.Key.Name}.{name}")).FirstOrDefault(name => !byType.used.Contains(name));
            return unused is null ? (made, null) : (null, $"proptastic: {unused} is never drawn: {Named(type)} doesn't hold one");
        }
        catch (Refused refused)
        {
            return (null, refused.Message);
        }
    }

    /// <summary>A type's name as C# writes it, its type arguments included.</summary>
    internal static string Named(Type type) =>
        type.IsGenericType
            ? $"{type.Name[..type.Name.IndexOf('`', StringComparison.Ordinal)]}<{string.Join(", ", type.GetGenericArguments().Select(Named))}>"
            : type.Name;

    private int DepthIn(Source source) => depths.GetOrCreateValue(source).Value;

    private Domain<object?> Domain(Type type)
    {
        if (Scalars.Of(type) is { } scalar)
        {
            return scalar;
        }
        if (Nullable.GetUnderlyingType(type) is { } underlying)
        {
            return Optional(Domain(underlying));
        }
        if (type.IsEnum)
        {
            return Scalars.Boxed(Properties.Elements(Enum.GetValues(type).Cast<object?>().ToArray()));
        }
        if (Collection(type) is { } collection)
        {
            return collection;
        }
        if (making.TryGetValue(type, out var back))
        {
            reachedBack = true;
            return back;
        }
        if (Unset(type) is { Length: > 0 } unset)
        {
            throw new Refused(
                $"proptastic: {Named(type)} has required members, {string.Join(", ", unset)}, which Any<{Named(type)}>() would leave unset: it draws a record through its positional constructor. Draw it with Domain(…, (…) => new {Named(type)} {{ … }})");
        }
        if (IsRecord(type))
        {
            return WithBackReference(type);
        }
        return Variants(type) is { Length: > 0 } variants ? WithBackReference(type, () => SumType(type, variants)) : throw NotDrawable(type);
    }

    /// <summary>
    /// The records that derive from <paramref name="type"/>, an abstract record, in its assembly, in
    /// the order they're declared: a sum type's variants, as decision 84 has them. None for another type.
    /// </summary>
    private static Type[] Variants(Type type) =>
        type.IsAbstract && type.GetProperty("EqualityContract", BindingFlags.Instance | BindingFlags.NonPublic) is not null
            ? [.. type.Assembly.GetTypes().Where(derived => derived.BaseType == type).OrderBy(derived => derived.MetadataToken)]
            : [];

    /// <summary>
    /// A sum type: one of its variants, each drawn as its type says, the first the simplest. Past
    /// <see cref="Deep"/> levels, only those that can't reach a type being drawn are picked, so
    /// every draw ends; with none that can't, it is refused.
    /// </summary>
    private Domain<object?> SumType(Type type, Type[] variants)
    {
        var all = new List<Domain<object?>>();
        var ending = new List<Domain<object?>>();
        foreach (var variant in variants)
        {
            var before = reachedBack;
            reachedBack = false;
            var domain = Domain(variant);
            if (!reachedBack)
            {
                ending.Add(domain);
            }
            reachedBack = before || reachedBack;
            all.Add(domain);
        }
        if (ending.Count == 0)
        {
            throw new Refused($"proptastic: {Named(type)} has no record that ends a draw: each holds a {Named(type)} again, so give it one that doesn't");
        }
        var any = new OneOf<object?>(all);
        var ends = new OneOf<object?>(ending);
        return new Made<object?>(source => source.Draw(DepthIn(source) >= Deep ? ends : any), any.Refusal);
    }

    /// <summary>An optional value: none about one try in four, as <c>Optionals</c> draws.</summary>
    private static Domain<object?> Optional(Domain<object?> values) => new Optionals<object?, object?>(values, value => value, null);

    /// <summary>An array, list, set or dictionary from its element types; null for any other type.</summary>
    private Domain<object?>? Collection(Type type)
    {
        if (type.IsSZArray)
        {
            var element = type.GetElementType()!;
            return Tracked<List<object?>, Lists<object?>>(element, elements => Properties.Lists(elements), list => Filled(Array.CreateInstance(element, list.Count), list));
        }
        if (!type.IsGenericType)
        {
            return null;
        }
        var arguments = type.GetGenericArguments();
        var definition = type.GetGenericTypeDefinition();
        if (ListTypes.Contains(definition))
        {
            return Tracked<List<object?>, Lists<object?>>(arguments[0], elements => Properties.Lists(elements), list => Filled((IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(arguments))!, list));
        }
        if (SetTypes.Contains(definition))
        {
            return Tracked<HashSet<object?>, Sets<object?>>(arguments[0], elements => Properties.Sets(elements), set => Added(typeof(HashSet<>).MakeGenericType(arguments), set));
        }
        return MapTypes.Contains(definition) ? Map(arguments) : null;
    }

    /// <summary>
    /// A collection of <paramref name="element"/>, made by <paramref name="sized"/> and turned into
    /// its type by <paramref name="typed"/>; shortened at each level deep when its element reaches back.
    /// </summary>
    private Domain<object?> Tracked<TCollection, TSized>(Type element, Func<Domain<object?>, TSized> sized, Func<TCollection, object> typed)
        where TSized : Sized<TCollection, TSized>
    {
        var before = reachedBack;
        reachedBack = false;
        var collection = sized(Domain(element));
        var reached = reachedBack;
        reachedBack = before || reached;
        if (!reached)
        {
            return Scalars.Boxed(collection.Map(typed));
        }
        var byLevel = Enumerable.Range(0, Deep)
            .Select(level => collection.AverageSize(Sizing.MoreChance / (1 - Sizing.MoreChance) / (1 << (2 * level))).Map(typed))
            .ToArray();
        return new Made<object?>(source => source.Draw(byLevel[Math.Min(DepthIn(source), Deep - 1)]));
    }

    private Domain<object?> Map(Type[] arguments)
    {
        var keys = Domain(arguments[0]);
        var values = Domain(arguments[1]);
        var dictionary = typeof(Dictionary<,>).MakeGenericType(arguments);
        return Scalars.Boxed(Properties.Maps(new NotNull(keys), values).Map(map =>
        {
            var typed = (IDictionary)Activator.CreateInstance(dictionary)!;
            foreach (var (key, value) in map)
            {
                typed.Add(key, value);
            }
            return typed;
        }));
    }

    private static object Filled(IList typed, List<object?> items)
    {
        for (var at = 0; at < items.Count; at++)
        {
            if (typed.IsFixedSize)
            {
                typed[at] = items[at];
            }
            else
            {
                typed.Add(items[at]);
            }
        }
        return typed;
    }

    private static object Added(Type set, HashSet<object?> items)
    {
        var typed = Activator.CreateInstance(set)!;
        var add = set.GetMethod(nameof(HashSet<object>.Add))!;
        foreach (var item in items)
        {
            add.Invoke(typed, [item]);
        }
        return typed;
    }

    /// <summary>Whether <paramref name="type"/> is a record, class or struct, with a positional constructor.</summary>
    private static bool IsRecord(Type type) =>
        !type.IsAbstract
        && (type.GetProperty("EqualityContract", BindingFlags.Instance | BindingFlags.NonPublic) is not null
            || (type.IsValueType && type.GetMethod("PrintMembers", BindingFlags.Instance | BindingFlags.NonPublic) is not null))
        && Positional(type) is not null;

    /// <summary>
    /// The <c>required</c> members of <paramref name="type"/> its positional constructor doesn't
    /// set, by name: none where it has none, or the constructor says it sets them.
    /// </summary>
    private static string[] Unset(Type type)
    {
        if (!Marked(type, RequiredMember) || (Positional(type) is { } positional && Marked(positional, SetsRequiredMembers)))
        {
            return [];
        }
        return [.. type.GetMembers(BindingFlags.Instance | BindingFlags.Public)
            .Where(member => member is PropertyInfo or FieldInfo && Marked(member, RequiredMember))
            .OrderBy(member => member.MetadataToken)
            .Select(member => member.Name)];
    }

    private const string RequiredMember = "System.Runtime.CompilerServices.RequiredMemberAttribute";

    private const string SetsRequiredMembers = "System.Diagnostics.CodeAnalysis.SetsRequiredMembersAttribute";

    /// <summary>
    /// Whether <paramref name="member"/> carries the attribute named <paramref name="attribute"/>,
    /// read by name: code built for .NET Standard, as Unity's is, marks <c>required</c> with an
    /// attribute of its own, which isn't the runtime's type, or proptastic's.
    /// </summary>
    private static bool Marked(MemberInfo member, string attribute) =>
        member.CustomAttributes.Any(data => data.AttributeType.FullName == attribute);

    /// <summary>The record's positional constructor: the public one with the most parameters, each a property of its name.</summary>
    private static ConstructorInfo? Positional(Type type) =>
        type.GetConstructors()
            .Where(constructor => constructor.GetParameters().All(parameter => type.GetProperty(parameter.Name!)?.PropertyType == parameter.ParameterType))
            .OrderByDescending(constructor => constructor.GetParameters().Length)
            .FirstOrDefault();

    /// <summary>A record's domain, or a sum type's from <paramref name="make"/>, made with a back reference for it to meet itself by.</summary>
    private Domain<object?> WithBackReference(Type type, Func<Domain<object?>>? make = null)
    {
        var reference = new BackReference(type, this);
        making[type] = reference;
        try
        {
            var made = make is null ? Record(type) : make();
            reference.Made = made;
            return made;
        }
        finally
        {
            making.Remove(type);
        }
    }

    /// <summary>A record, each property drawn as its type says, in its constructor's order.</summary>
    private Domain<object?> Record(Type type)
    {
        var constructor = Positional(type)!;
        var fields = constructor.GetParameters().Select(parameter => Property(type, parameter)).ToArray();
        return new Constructed(type, constructor, fields);
    }

    /// <summary>A record property's domain: its override, or else its type's, optional where its type says it may be null.</summary>
    private Domain<object?> Property(Type type, ParameterInfo parameter)
    {
        if (overrides.TryGetValue(type, out var given) && given.TryGetValue(parameter.Name!, out var overridden))
        {
            used.Add($"{type.Name}.{parameter.Name}");
            return overridden;
        }
        var domain = Domain(parameter.ParameterType);
        var mayBeNull = !parameter.ParameterType.IsValueType && ParameterNulls.MayBeNull(parameter);
        if (domain is BackReference back && !mayBeNull && Variants(back.Type).Length == 0)
        {
            throw new Refused(
                $"proptastic: {type.Name}.{parameter.Name} is a {back.Type.Name}, which holds itself with no way to stop: make it nullable or a list");
        }
        return mayBeNull ? Optional(domain) : domain;
    }

    private static Refused NotDrawable(Type type) =>
        new($"proptastic: no domain for {Named(type)}: a scalar, an enum, a record, a nullable type or a collection of one can be drawn by type; for an abstract type with no records of its own, OneOf(Any<…>(), …) its records, or for another, Domain(source => …)");

    /// <summary>A type that can't be drawn, refused naming it.</summary>
    private sealed class Refused(string message) : Exception(message);

    /// <summary>A type met again while it is being made: drawn by its domain once that's made.</summary>
    private sealed class BackReference(Type type, ByType byType) : Domain<object?>
    {
        internal Type Type => type;

        internal Domain<object?>? Made { get; set; }

        internal override string Shape => $"Back({ByType.Named(type)})";

        public override object? Draw(Source source)
        {
            var depth = byType.depths.GetOrCreateValue(source);
            depth.Value++;
            try
            {
                return source.Draw(Made!);
            }
            finally
            {
                depth.Value--;
            }
        }
    }

    /// <summary>A record made by its constructor from a value of each of its properties' domains.</summary>
    private sealed class Constructed(Type type, ConstructorInfo constructor, Domain<object?>[] fields) : Domain<object?>
    {
        internal override string? Refusal => fields.Select(each => each.Refusal).FirstOrDefault(refusal => refusal is not null);

        internal override string Shape => $"Record({ByType.Named(type)}:{string.Join(",", fields.Select(each => each.Shape))})";

        public override object? Draw(Source source)
        {
            var record = source.Open(Label.Record);
            var values = fields.Select(each => source.Draw(each, Label.Field)).ToArray();
            source.Close(record);
            try
            {
                return constructor.Invoke(values);
            }
            catch (TargetInvocationException refused)
            {
                // its constructor refused the values: an input the property isn't about
                source.Reject($"{type.Name}'s constructor");
                _ = refused;
                return null;
            }
        }
    }

    /// <summary>A key domain's values, never null, as a dictionary's keys are.</summary>
    private sealed class NotNull(Domain<object?> keys) : Domain<object>
    {
        internal override string? Refusal => keys.Refusal;

        internal override string Shape => keys.Shape;

        public override object Draw(Source source) => source.Draw(keys)!;
    }
}
