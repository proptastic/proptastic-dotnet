using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Proptastic.Json;

/// <summary>
/// A JSON value the library builds an event or the manifest from, and reads the manifest back
/// as: the library's own, the same on .NET 10 and .NET Standard 2.1, so the files each writes are
/// the same bytes. Its members are those of System.Text.Json's nodes the library used.
/// </summary>
internal abstract class JsonNode
{
    /// <summary>A member's value; only an object has members.</summary>
    public virtual JsonNode? this[string name]
    {
        get => throw new InvalidOperationException($"a JSON {Kind} has no members");
        set => throw new InvalidOperationException($"a JSON {Kind} has no members");
    }

    /// <summary>What kind of JSON value it is, as a refusal names it.</summary>
    private protected abstract string Kind { get; }

    /// <summary>A text, or null for null.</summary>
    public static implicit operator JsonNode?(string? text) => text is null ? null : new JsonValue(JsonValue.Shape.Text, text);

    /// <summary>True or false.</summary>
    public static implicit operator JsonNode(bool flag) => new JsonValue(JsonValue.Shape.Literal, flag ? "true" : "false");

    /// <summary>True, false, or null.</summary>
    public static implicit operator JsonNode?(bool? flag) => flag is { } said ? said : null;

    /// <summary>A whole number.</summary>
    public static implicit operator JsonNode(int number) => new JsonValue(JsonValue.Shape.Literal, number.ToString(CultureInfo.InvariantCulture));

    /// <summary>A whole number, or null.</summary>
    public static implicit operator JsonNode?(int? number) => number is { } said ? said : null;

    /// <summary>A whole number.</summary>
    public static implicit operator JsonNode(long number) => new JsonValue(JsonValue.Shape.Literal, number.ToString(CultureInfo.InvariantCulture));

    /// <summary>A whole number, or null.</summary>
    public static implicit operator JsonNode?(long? number) => number is { } said ? said : null;

    /// <summary>A whole number.</summary>
    public static implicit operator JsonNode(ulong number) => new JsonValue(JsonValue.Shape.Literal, number.ToString(CultureInfo.InvariantCulture));

    /// <summary>A number, in the fewest digits that read back.</summary>
    public static implicit operator JsonNode(double number) => new JsonValue(JsonValue.Shape.Literal, JsonText.Number(number));

    /// <summary>A number, or null.</summary>
    public static implicit operator JsonNode?(double? number) => number is { } said ? said : null;

    /// <summary>The text it is; it throws where it isn't one.</summary>
    public static explicit operator string?(JsonNode? node) => node switch
    {
        null => null,
        JsonValue { Is: JsonValue.Shape.Text } text => text.Said,
        _ => throw new InvalidOperationException($"a JSON {node.Kind} isn't a string"),
    };

    /// <summary><paramref name="text"/> read as JSON; it throws a <see cref="JsonException"/> where it isn't.</summary>
    public static JsonNode? Parse(string text) => JsonReader.Read(text);

    /// <summary>A copy, none of it shared.</summary>
    public abstract JsonNode DeepClone();

    /// <summary>It, as one line of JSON.</summary>
    public string ToJsonString()
    {
        var json = new StringBuilder();
        WriteTo(json);
        return json.ToString();
    }

    /// <summary>Writes it to <paramref name="json"/>.</summary>
    internal abstract void WriteTo(StringBuilder json);

    /// <summary>Writes <paramref name="node"/> to <paramref name="json"/>, <c>null</c> for null.</summary>
    internal static void Write(StringBuilder json, JsonNode? node)
    {
        if (node is null)
        {
            json.Append("null");
            return;
        }
        node.WriteTo(json);
    }
}

/// <summary>A string, a number, true or false: a number and a literal as their JSON text.</summary>
internal sealed class JsonValue : JsonNode
{
    internal JsonValue(Shape shape, string said) => (Is, Said) = (shape, said);

    /// <summary>Whether it's a string, or a number or literal written as it is.</summary>
    internal enum Shape
    {
        /// <summary>A string.</summary>
        Text,

        /// <summary>A number, true or false.</summary>
        Literal,
    }

    /// <summary>Which it is.</summary>
    internal Shape Is { get; }

    /// <summary>The string, or the number's or literal's JSON text.</summary>
    internal string Said { get; }

    private protected override string Kind => Is == Shape.Text ? "string" : "value";

    /// <inheritdoc/>
    public override JsonNode DeepClone() => new JsonValue(Is, Said);

    internal override void WriteTo(StringBuilder json)
    {
        if (Is == Shape.Text)
        {
            JsonText.String(json, Said);
            return;
        }
        json.Append(Said);
    }
}

/// <summary>An object: its members in the order they were first set.</summary>
internal sealed class JsonObject : JsonNode, IEnumerable<KeyValuePair<string, JsonNode?>>
{
    private readonly List<KeyValuePair<string, JsonNode?>> members = [];

    /// <summary>An object with no members.</summary>
    public JsonObject()
    {
    }

    /// <summary>An object of <paramref name="members"/>, in order.</summary>
    public JsonObject(IEnumerable<KeyValuePair<string, JsonNode?>> members)
    {
        foreach (var (name, value) in members)
        {
            this[name] = value;
        }
    }

    private protected override string Kind => "object";

    /// <summary>The member named <paramref name="name"/>, or null; set, a new one goes last and one there keeps its place.</summary>
    public override JsonNode? this[string name]
    {
        get => members.FirstOrDefault(member => member.Key == name).Value;
        set
        {
            var place = members.FindIndex(member => member.Key == name);
            if (place < 0)
            {
                members.Add(new(name, value));
                return;
            }
            members[place] = new(name, value);
        }
    }

    /// <inheritdoc/>
    public override JsonNode DeepClone() => new JsonObject(members.Select(member => new KeyValuePair<string, JsonNode?>(member.Key, member.Value?.DeepClone())));

    /// <inheritdoc/>
    public IEnumerator<KeyValuePair<string, JsonNode?>> GetEnumerator() => members.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    internal override void WriteTo(StringBuilder json)
    {
        json.Append('{');
        for (var place = 0; place < members.Count; place++)
        {
            if (place > 0)
            {
                json.Append(',');
            }
            JsonText.String(json, members[place].Key);
            json.Append(':');
            Write(json, members[place].Value);
        }
        json.Append('}');
    }
}

/// <summary>An array.</summary>
internal sealed class JsonArray : JsonNode, IEnumerable<JsonNode?>
{
    private readonly List<JsonNode?> items;

    /// <summary>An array of <paramref name="items"/>.</summary>
    public JsonArray(params JsonNode?[] items) => this.items = [.. items];

    private protected override string Kind => "array";

    /// <inheritdoc/>
    public override JsonNode DeepClone() => new JsonArray([.. items.Select(item => item?.DeepClone())]);

    /// <inheritdoc/>
    public IEnumerator<JsonNode?> GetEnumerator() => items.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    internal override void WriteTo(StringBuilder json)
    {
        json.Append('[');
        for (var place = 0; place < items.Count; place++)
        {
            if (place > 0)
            {
                json.Append(',');
            }
            Write(json, items[place]);
        }
        json.Append(']');
    }
}

/// <summary>Text that isn't JSON, where JSON was read.</summary>
internal sealed class JsonException : Exception
{
    /// <summary>Says why <paramref name="message"/>.</summary>
    public JsonException(string message)
        : base(message)
    {
    }

    /// <summary>Says nothing.</summary>
    public JsonException()
    {
    }

    /// <summary>Says why, and what went wrong beneath.</summary>
    public JsonException(string message, Exception inner)
        : base(message, inner)
    {
    }
}
