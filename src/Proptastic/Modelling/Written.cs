using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using Proptastic.Json;

namespace Proptastic.Modelling;

/// <summary>Why a value couldn't be written as a model's JSON.</summary>
internal sealed class NotWritten(string reason) : Exception(reason);

/// <summary>
/// A C# value as a model's JSON (the <c>modelJson</c> binding, E15): every integer type up to
/// <c>Int128</c>, <c>UInt128</c> and <c>BigInteger</c> an exact whole number; <c>float</c>,
/// <c>double</c> and <c>decimal</c> floating point; a <c>char</c> a string of one character; a
/// date or time its ISO 8601 text; an enum's value its name; any set a set, any other collection
/// an array, in order, and a tuple an array; a dictionary an object, its keys as strings. A record
/// that derives from an abstract record is a sum type's variant, tagged with its type's name,
/// <c>{"Deposit": {"amount": 5}}</c>, or <c>"Close"</c> with no properties; any other object is
/// its public properties, each named in camel case as Java's components are, or as
/// <c>[JsonPropertyName]</c> names it.
/// </summary>
internal static class Written
{
    internal static ModelJson Of(object? value) => Of(value, tla: false);

    /// <summary>
    /// <paramref name="value"/> as a model's JSON, or, where <paramref name="tla"/>, as a spec's
    /// state is written for TLA+ (the <c>tlaValues</c> binding, E30): a variant without its tag,
    /// its properties alone, and an <see cref="ITlaValue"/> as it says.
    /// </summary>
    internal static ModelJson Of(object? value, bool tla) => value switch
    {
        null => ModelJson.Null,
        ITlaValue said when tla => Specs.TlaJson.Of(Specs.TlaReader.Read(said.Tla)),
        _ when Report.Dialect.Current is { } dialect && dialect.Plain(value, tla, out var plain) => Of(plain, tla),
        bool flag => ModelJson.Of(flag),
        string text => new ModelJson.Str(text),
        char single => new ModelJson.Str(single.ToString()),
        Rune rune => new ModelJson.Str(rune.ToString()),
        double number => new ModelJson.Float(number),
        float number => new ModelJson.Float(number),
        decimal number => new ModelJson.Float((double)number),
#if NET
        Half number => new ModelJson.Float((double)number),
#endif
        BigInteger whole => new ModelJson.Whole(whole),
        Int128 whole => new ModelJson.Whole(whole),
        UInt128 whole => new ModelJson.Whole(whole),
        Enum named => new ModelJson.Str(EnumName(named)),
        _ when Whole(value) is { } whole => new ModelJson.Whole(whole),
        _ when Timed(value) is { } text => new ModelJson.Str(text),
        ITuple tuple => new ModelJson.Arr([.. Enumerable.Range(0, tuple.Length).Select(place => Of(tuple[place], tla))]),
        IDictionary map => Map(map, tla),
        IEnumerable items when IsSet(value) => new ModelJson.SetOf([.. items.Cast<object?>().Select(item => Of(item, tla))]),
        IEnumerable items => new ModelJson.Arr([.. items.Cast<object?>().Select(item => Of(item, tla))]),
        _ => Object(value, tla),
    };

    private static BigInteger? Whole(object value) => value switch
    {
        sbyte or byte or short or ushort or int or uint or long or nint => new BigInteger(Convert.ToInt64(value, CultureInfo.InvariantCulture)),
        ulong or nuint => new BigInteger(Convert.ToUInt64(value, CultureInfo.InvariantCulture)),
        _ => null,
    };

    private static string? Timed(object value) => value switch
    {
#if NET
        DateOnly date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        TimeOnly time => time.ToString("HH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture).TrimEnd('.'),
#endif
        DateTime moment => moment.ToString("O", CultureInfo.InvariantCulture),
        DateTimeOffset moment => moment.ToString("O", CultureInfo.InvariantCulture),
        TimeSpan length => Iso(length),
        Guid id => id.ToString(),
        _ => null,
    };

    /// <summary>A length of time as Java's <c>Duration</c> writes it: <c>PT25H</c>, <c>PT1H30M</c>, <c>PT1.5S</c>, <c>PT-1M-30S</c>, <c>PT0S</c>.</summary>
    internal static string Iso(TimeSpan length)
    {
        if (length == TimeSpan.Zero)
        {
            return "PT0S";
        }
        var seconds = length.Ticks / TimeSpan.TicksPerSecond;
        var fraction = length.Ticks % TimeSpan.TicksPerSecond;
        var written = new StringBuilder("PT");
        Part(written, seconds / 3600, "H");
        Part(written, seconds % 3600 / 60, "M");
        if (seconds % 60 == 0 && fraction == 0)
        {
            return written.ToString();
        }
        written.Append(seconds % 60 == 0 && fraction < 0 ? "-0" : (seconds % 60).ToString(CultureInfo.InvariantCulture));
        if (fraction != 0)
        {
            written.Append('.').Append(Math.Abs(fraction).ToString("D7", CultureInfo.InvariantCulture).TrimEnd('0'));
        }
        return written.Append('S').ToString();
    }

    private static void Part(StringBuilder written, long count, string unit)
    {
        if (count != 0)
        {
            written.Append(count.ToString(CultureInfo.InvariantCulture)).Append(unit);
        }
    }

    private static string EnumName(Enum named)
    {
        var name = named.ToString();
        return Renamed(named.GetType().GetField(name), "JsonStringEnumMemberNameAttribute") ?? name;
    }

    private static bool IsSet(object value) =>
        value.GetType().GetInterfaces().Any(face => face.IsGenericType
            && (face.GetGenericTypeDefinition() == typeof(ISet<>) || face.GetGenericTypeDefinition() == typeof(IReadOnlySet<>)));

    /// <summary>A dictionary as an object, its keys as strings: a string as it is, a whole number in decimal, a boolean, an enum by its name; refused for any other key.</summary>
    internal static ModelJson.Obj Map(IDictionary map, bool tla)
    {
        var members = new List<(string, ModelJson)>();
        foreach (DictionaryEntry entry in map)
        {
            var key = Of(entry.Key) switch
            {
                ModelJson.Str text => text.Value,
                ModelJson.Whole or ModelJson.Literal => Of(entry.Key).Line,
                var other => throw new NotWritten($"a map's key is written as a string, a number or an enum's name, not {other.Line}"),
            };
            members.Add((key, Of(entry.Value, tla)));
        }
        return new ModelJson.Obj([.. members.OrderBy(member => member.Item1, StringComparer.Ordinal)]);
    }

    /// <summary>An object's public properties; a variant of an abstract record tagged with its type's name.</summary>
    private static ModelJson Object(object value, bool tla)
    {
        var type = value.GetType();
        var fields = Properties(type).Select(property => (Named(property), Of(property.GetValue(value), tla))).ToList();
        if (!IsVariant(type))
        {
            return new ModelJson.Obj(fields);
        }
        if (tla)
        {
            return fields.Count == 0 ? new ModelJson.Str(type.Name) : new ModelJson.Obj(fields);
        }
        return fields.Count == 0 ? new ModelJson.Str(type.Name) : new ModelJson.Obj([(type.Name, new ModelJson.Obj(fields))]);
    }

    /// <summary>The public properties a value is written as: neither an indexer nor a record's own, nor an <see cref="ITlaValue"/>'s <c>Tla</c>, which says the value only to a spec.</summary>
    private static IEnumerable<PropertyInfo> Properties(Type type)
    {
        var said = typeof(ITlaValue).IsAssignableFrom(type) ? type.GetInterfaceMap(typeof(ITlaValue)).TargetMethods : [];
        return type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => property.GetIndexParameters().Length == 0 && property.Name != "EqualityContract" && property.GetMethod is { } getter && !said.Contains(getter));
    }

    private static string Named(PropertyInfo property) =>
        Renamed(property, "JsonPropertyNameAttribute") ?? CamelCase(property.Name);

    /// <summary>
    /// The name System.Text.Json's attribute <paramref name="attribute"/> gives
    /// <paramref name="member"/>, where it has one: found by its name, so a project without
    /// System.Text.Json, as a Unity project is, has none, and one with it names as it did.
    /// </summary>
    private static string? Renamed(MemberInfo? member, string attribute) =>
        member?.GetCustomAttributesData()
            .FirstOrDefault(data => data.AttributeType.FullName == "System.Text.Json.Serialization." + attribute)
            ?.ConstructorArguments.FirstOrDefault().Value as string;

    /// <summary>
    /// <paramref name="name"/> in camel case as System.Text.Json's policy writes it: its leading
    /// capitals lower case, but for the last of a run a lower-case letter follows, so
    /// <c>URLValue</c> is <c>urlValue</c> and <c>Id</c> is <c>id</c>.
    /// </summary>
    internal static string CamelCase(string name)
    {
        if (name.Length == 0 || !char.IsUpper(name[0]))
        {
            return name;
        }
        var letters = name.ToCharArray();
        for (var place = 0; place < letters.Length; place++)
        {
            if (place == 1 && !char.IsUpper(letters[place]))
            {
                break;
            }
            var hasNext = place + 1 < letters.Length;
            if (place > 0 && hasNext && !char.IsUpper(letters[place + 1]))
            {
                if (letters[place + 1] == ' ')
                {
                    letters[place] = char.ToLowerInvariant(letters[place]);
                }
                break;
            }
            letters[place] = char.ToLowerInvariant(letters[place]);
        }
        return new string(letters);
    }

    /// <summary>Whether <paramref name="type"/> is a record deriving from an abstract record: a sum type's variant.</summary>
    private static bool IsVariant(Type type) =>
        type.BaseType is { IsAbstract: true } parent && parent != typeof(object) && parent.GetMethod("<Clone>$") is not null;
}

/// <summary>A model's line read as its JSON: whole numbers exact, any other number floating point.</summary>
internal static class Read
{
    /// <summary><paramref name="line"/> as JSON; it throws a <see cref="JsonException"/> where it isn't.</summary>
    internal static ModelJson Of(string line) => Of(JsonNode.Parse(line));

    private static ModelJson Of(JsonNode? node) => node switch
    {
        null => ModelJson.Null,
        JsonValue { Is: JsonValue.Shape.Text } text => new ModelJson.Str(text.Said),
        JsonValue { Said: "true" } => ModelJson.Of(true),
        JsonValue { Said: "false" } => ModelJson.Of(false),
        JsonValue number => Number(number.Said),
        JsonArray items => new ModelJson.Arr([.. items.Select(Of)]),
        _ => new ModelJson.Obj([.. ((JsonObject)node).Select(member => (member.Key, Of(member.Value)))]),
    };

    private static ModelJson Number(string raw) =>
        raw.IndexOfAny(['.', 'e', 'E']) < 0
            ? new ModelJson.Whole(BigInteger.Parse(raw, CultureInfo.InvariantCulture))
            : new ModelJson.Float(Floating(raw));

    /// <summary>
    /// A JSON number as a double, one past <c>double.MaxValue</c> an infinity, as .NET 10 reads it:
    /// Unity's Mono throws there, as .NET Framework did.
    /// </summary>
    private static double Floating(string raw)
    {
        try
        {
            return double.Parse(raw, CultureInfo.InvariantCulture);
        }
        catch (OverflowException)
        {
            return raw.StartsWith('-') ? double.NegativeInfinity : double.PositiveInfinity;
        }
    }
}
