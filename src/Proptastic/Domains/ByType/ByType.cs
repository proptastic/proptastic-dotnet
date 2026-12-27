using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Proptastic;

/// <summary>
/// <c>Any&lt;T&gt;()</c>'s domain, found from the type by reflection (decision 84): scalars from
/// their words, enums, positional records property by property, and each <c>required</c> member
/// their constructors don't set, nullable types as optionals, and arrays, lists, sets and
/// dictionaries from their element types.
/// </summary>
/// <remarks>
/// A type may reach itself, as <c>record Node(int Value, List&lt;Node&gt; Children)</c> does: it is
/// then drawn through a back reference, and the draw is a level deeper each time it comes back into
/// a record or sum type it's inside, whichever, as Rust's and Swift's are. Past <see cref="Deep"/>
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

    /// <summary>What each source's draw is inside, and how deep.</summary>
    private readonly ConditionalWeakTable<Source, Nesting> nestings = [];

    /// <summary>Each record's properties given their own domains, by name.</summary>
    private readonly IReadOnlyDictionary<Type, IReadOnlyDictionary<string, Domain<object?>>> overrides;

    /// <summary>The overrides a property was drawn from, as <c>Record.Property</c>.</summary>
    private readonly HashSet<string> used = [];

    /// <summary>The types a back reference was handed out for while making the domain in hand.</summary>
    private HashSet<Type> reached = [];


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

    private int DepthIn(Source source) => nestings.GetOrCreateValue(source).Depth;

    private Domain<object?> Domain(Type type)
    {
        if (Unmade(type) is { } unmade)
        {
            return unmade;
        }
        if (making.TryGetValue(type, out var back))
        {
            reached.Add(type);
            return back;
        }
        if (IsRecord(type))
        {
            return WithBackReference(type);
        }
        return Variants(type) is { Length: > 0 } variants ? WithBackReference(type, () => SumType(type, variants)) : throw NotDrawable(type);
    }

    /// <summary>
    /// <paramref name="type"/>'s domain where it's one no record is made in: a scalar, a nullable,
    /// an enum or a collection; null for another type.
    /// </summary>
    private Domain<object?>? Unmade(Type type)
    {
        if (Scalars.Of(type) is { } scalar)
        {
            return scalar;
        }
        if (Nullable.GetUnderlyingType(type) is { } underlying)
        {
            return OptionalOf(() => Domain(underlying));
        }
        if (type.IsEnum)
        {
            return Scalars.Boxed(Properties.Elements(Enum.GetValues(type).Cast<object?>().ToArray()));
        }
        return Collection(type);
    }

    /// <summary>
    /// The records that derive from <paramref name="type"/>, an abstract record, in its assembly, in
    /// the order they're declared: a sum type's variants, as decision 84 has them. None for another type.
    /// </summary>
    internal static Type[] Variants(Type type) =>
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
            var (domain, reachesBack, _) = Tracking(() => Domain(variant));
            if (!reachesBack)
            {
                ending.Add(domain);
            }
            all.Add(domain);
        }
        if (ending.Count == 0)
        {
            throw new Refused($"proptastic: {Named(type)} has no record that ends a draw: each holds a {Named(type)} again, so give it one that doesn't");
        }
        return Picking(new OneOf<object?>(all), new OneOf<object?>(ending));
    }

    /// <summary>
    /// A sum type's case, from <paramref name="any"/>, or past <see cref="Deep"/> levels from
    /// <paramref name="ends"/>: drawn as being drawn, but not a level deeper, as the sum type was.
    /// </summary>
    private Made<object?> Picking(OneOf<object?> any, OneOf<object?> ends) =>
        new(
            source =>
            {
                var picked = DepthIn(source) >= Deep ? ends : any;
                nestings.GetOrCreateValue(source).Picked();
                return source.Draw(picked);
            },
            any.Refusal);

    /// <summary>An optional value: none about one try in four, as <c>Optionals</c> draws.</summary>
    private static Domain<object?> Optional(Domain<object?> values) => new Optionals<object?, object?>(values, value => value, null);

    /// <summary>An array, list, set or dictionary from its element types; null for any other type.</summary>
    private Domain<object?>? Collection(Type type)
    {
        if (type.IsSZArray && type.GetElementType() is { } element)
        {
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
            // CreateInstance makes null only of a Nullable<T>, and a List<T> isn't one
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
        // shortened where its element reached any back reference, its own type's too, as Java's is
        var (elements, _, reachedAny) = Tracking(() => Domain(element));
        var collection = sized(elements);
        if (!reachedAny)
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
        // a key is never null, so a nullable key type's keys are its underlying type's, int for int?
        var keys = Domain(Nullable.GetUnderlyingType(arguments[0]) ?? arguments[0]);
        var values = Domain(arguments[1]);
        var dictionary = typeof(Dictionary<,>).MakeGenericType(arguments);
        return Scalars.Boxed(Properties.Maps(new NotNull(keys), values).Map(map =>
        {
            // CreateInstance makes null only of a Nullable<T>, and a Dictionary<K, V> isn't one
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
        // CreateInstance makes null only of a Nullable<T>, and a HashSet<T> isn't one
        var typed = Activator.CreateInstance(set)!;
        // every HashSet<T> has Add
        var add = set.GetMethod(nameof(HashSet<object>.Add))!;
        foreach (var item in items)
        {
            add.Invoke(typed, [item]);
        }
        return typed;
    }

    /// <summary>
    /// Whether <paramref name="type"/> is a record, class or struct, with a positional constructor,
    /// or a record struct with none, made as its default.
    /// </summary>
    private static bool IsRecord(Type type) =>
        !type.IsAbstract
        && (type.GetProperty("EqualityContract", BindingFlags.Instance | BindingFlags.NonPublic) is not null
            || (type.IsValueType && type.GetMethod("PrintMembers", BindingFlags.Instance | BindingFlags.NonPublic) is not null))
        && (Positional(type) is not null || type.IsValueType);

    /// <summary>
    /// The <c>required</c> members of <paramref name="type"/> its constructor doesn't take, in the
    /// order they're declared, so a seed draws them in the same order every run: none where the
    /// constructor says it sets them.
    /// </summary>
    private static MemberInfo[] Required(Type type, ConstructorInfo? constructor)
    {
        if (constructor is not null && RequiredMembers.SetBy(constructor))
        {
            return [];
        }
        var taken = constructor?.GetParameters().Select(parameter => parameter.Name).ToHashSet(StringComparer.Ordinal) ?? [];
        return [.. DeclaredOrder.Of(type.GetMembers(BindingFlags.Instance | BindingFlags.Public)
            .Where(member => RequiredMembers.Is(member) && !taken.Contains(member.Name)))];
    }

    /// <summary>The record's positional constructor: the public one with the most parameters, each a property of its name.</summary>
    private static ConstructorInfo? Positional(Type type) =>
        type.GetConstructors()
            .Where(constructor => constructor.GetParameters().All(parameter => parameter.Name is { } name && type.GetProperty(name)?.PropertyType == parameter.ParameterType))
            .OrderByDescending(constructor => constructor.GetParameters().Length)
            .FirstOrDefault();

    /// <summary>A record's domain, or a sum type's from <paramref name="make"/>, made with a back reference for it to meet itself by.</summary>
    private Domain<object?> WithBackReference(Type type, Func<Domain<object?>>? make = null)
    {
        var reference = new BackReference(type);
        making[type] = reference;
        try
        {
            var made = new Entered(type, make is null ? Record(type) : make(), this);
            reference.Made = made;
            return made;
        }
        finally
        {
            making.Remove(type);
        }
    }

    /// <summary>
    /// A record, each property drawn as its type says, in its constructor's order, then each
    /// <c>required</c> member its constructor doesn't set, as a positional property is.
    /// </summary>
    private Domain<object?> Record(Type type)
    {
        var constructor = Positional(type);
        var fields = constructor?.GetParameters()
            // Positional takes only a constructor whose every parameter is named for a property
            .Select(parameter => Member(type, new Wanted(parameter.Name!, parameter.ParameterType, () => ParameterNulls.MayBeNull(parameter))))
            .ToArray() ?? [];
        var required = Required(type, constructor);
        var members = required
            .Select(member => Member(type, new Wanted(member.Name, Held(member), () => ParameterNulls.MayBeNull(member))))
            .ToArray();
        return new Constructed(type, constructor, fields, new Setters(required, members));
    }

    /// <summary>What a property or field holds.</summary>
    private static Type Held(MemberInfo member) => member is PropertyInfo property ? property.PropertyType : ((FieldInfo)member).FieldType;

    /// <summary>A member a record's value is made with: its name, its type, and whether it's annotated to take null.</summary>
    private sealed record Wanted(string Name, Type Type, Func<bool> MayBeNull);

    /// <summary>A record member's domain: its override, or else its type's, optional where it's annotated to take null.</summary>
    private Domain<object?> Member(Type type, Wanted wanted)
    {
        if (overrides.TryGetValue(type, out var given) && given.TryGetValue(wanted.Name, out var overridden))
        {
            used.Add($"{type.Name}.{wanted.Name}");
            return overridden;
        }
        var mayBeNull = !wanted.Type.IsValueType && wanted.MayBeNull();
        if (mayBeNull)
        {
            return OptionalOf(() => Domain(wanted.Type));
        }
        var domain = Domain(wanted.Type);
        if (domain is BackReference back && !mayBeNull && Variants(back.Type).Length == 0)
        {
            throw new Refused(
                $"proptastic: {type.Name}.{wanted.Name} is a {back.Type.Name}, which holds itself with no way to stop: make it nullable or a list");
        }
        return domain;
    }

    /// <summary>
    /// <paramref name="make"/>'s domain, whether it reaches a type still being made outside it, a
    /// back reference handed out for one of those at any depth, and whether it reached any at all.
    /// </summary>
    private (Domain<object?> Made, bool ReachesBack, bool ReachedAny) Tracking(Func<Domain<object?>> make)
    {
        var outside = reached;
        reached = [];
        try
        {
            var made = make();
            return (made, reached.Any(making.ContainsKey), reached.Count > 0);
        }
        finally
        {
            outside.UnionWith(reached);
            reached = outside;
        }
    }

    /// <summary>
    /// An optional value of <paramref name="make"/>'s domain: where that reaches a type still being
    /// made, as a tree's child does, it can hold two again at every level and never end, so past
    /// <see cref="Deep"/> levels it is none, as Rust's and Swift's are.
    /// </summary>
    private Domain<object?> OptionalOf(Func<Domain<object?>> make)
    {
        var (values, reachesBack, _) = Tracking(make);
        var optional = Optional(values);
        return reachesBack ? new Ending(optional, this) : optional;
    }

    private static Refused NotDrawable(Type type) =>
        new($"proptastic: no domain for {Named(type)}: a scalar, an enum, a record, a nullable type or a collection of one can be drawn by type; for an abstract type with no records of its own, OneOf(Any<…>(), …) its records, or for another, Domain(source => …)");

    /// <summary>A type that can't be drawn, refused naming it.</summary>
    private sealed class Refused(string message) : Exception(message);

    /// <summary>A type met again while it is being made: drawn by its domain once that's made.</summary>
    private sealed class BackReference(Type type) : Domain<object?>
    {
        internal Type Type => type;

        internal Domain<object?>? Made { get; set; }

        internal override string Shape => $"Back({ByType.Named(type)})";

        // a back reference is drawn only once the domain it refers back to is made
        public override object? Draw(Source source) => source.Draw(Made!);
    }

    /// <summary>
    /// A record's or sum type's domain, drawn inside its type: a level deeper where the draw is
    /// inside it already. Its shape and all else are <paramref name="domain"/>'s.
    /// </summary>
    private sealed class Entered(Type type, Domain<object?> domain, ByType byType) : Domain<object?>
    {
        internal override string? Refusal => domain.Refusal;

        internal override string? Name => domain.Name;

        internal override int Cases => domain.Cases;

        internal override string Shape => domain.Shape;

        internal override IReadOnlyList<ulong>? PlainChoices(object? value) => domain.PlainChoices(value);

        public override object? Draw(Source source)
        {
            var drawing = byType.nestings.GetOrCreateValue(source);
            var back = drawing.Enter(type);
            try
            {
                // drawn as it was before it was entered: source.Draw of this has asked its refusal
                return domain.Draw(source);
            }
            finally
            {
                drawing.Leave(back);
            }
        }
    }

    /// <summary>An optional value that reaches a type being drawn: drawn as <paramref name="optional"/>, but past <see cref="Deep"/> levels null, from no choice.</summary>
    private sealed class Ending(Domain<object?> optional, ByType byType) : Domain<object?>
    {
        internal override string? Refusal => optional.Refusal;

        internal override string Shape => optional.Shape;

        public override object? Draw(Source source) => byType.DepthIn(source) >= Deep ? null : source.Draw(optional);
    }

    /// <summary>The <c>required</c> members a record's constructor leaves to be set, and the domain each is drawn from.</summary>
    private sealed record Setters(MemberInfo[] Members, Domain<object?>[] Domains);

    /// <summary>
    /// A record made by its constructor from a value of each of its properties' domains, or as its
    /// default where it's a struct with none, then each <c>required</c> member set to a value of its own.
    /// </summary>
    private sealed class Constructed(Type type, ConstructorInfo? constructor, Domain<object?>[] fields, Setters setters) : Domain<object?>
    {
        private IEnumerable<Domain<object?>> All => fields.Concat(setters.Domains);

        internal override string? Refusal => All.Select(each => each.Refusal).FirstOrDefault(refusal => refusal is not null);

        internal override string Shape => $"Record({ByType.Named(type)}:{string.Join(",", All.Select(each => each.Shape))})";

        public override object? Draw(Source source)
        {
            var record = source.Open(Label.Record);
            var values = fields.Select(each => source.Draw(each, Label.Field)).ToArray();
            var set = setters.Domains.Select(each => source.Draw(each, Label.Field)).ToArray();
            source.Close(record);
            try
            {
                return Made(values, set);
            }
            catch (TargetInvocationException refused)
            {
                // its constructor or a setter refused the values: an input the property isn't about
                source.Reject($"{type.Name}'s constructor");
                _ = refused;
                return null;
            }
        }

        private object Made(object?[] values, object?[] set)
        {
            // with no constructor it's a struct, made by its default, and a Nullable<T> is no record
            var made = constructor is null ? Activator.CreateInstance(type)! : constructor.Invoke(values);
            for (var at = 0; at < set.Length; at++)
            {
                if (setters.Members[at] is PropertyInfo property)
                {
                    property.SetValue(made, set[at]);
                }
                else
                {
                    ((FieldInfo)setters.Members[at]).SetValue(made, set[at]);
                }
            }
            return made;
        }
    }

    /// <summary>A key domain's values, never null, as a dictionary's keys are.</summary>
    private sealed class NotNull(Domain<object?> keys) : Domain<object>
    {
        internal override string? Refusal => keys.Refusal;

        internal override string Shape => keys.Shape;

        // Map draws keys from a type's own domain, never an optional, which draws no null
        public override object Draw(Source source) => source.Draw(keys)!;
    }
}
