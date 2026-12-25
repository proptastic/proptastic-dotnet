// JSON as a page shows it: laid out over lines as Java's pages show the same files, which proptastic
// writes one line to a property or an event, so every edition's tab reads alike.
using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;

namespace Proptastic.Docs.Support;

/// <summary>
/// JSON laid out as Jackson's default pretty printer lays it out: each field of an object on a line
/// of its own, two spaces in for each object it's in, <c>"name" : value</c>; an array's values on
/// its line, <c>[ 1, 2 ]</c>, an object in one opening there, <c>[ {</c>; nothing in either
/// <c>{ }</c> and <c>[ ]</c>.
/// </summary>
internal static class LaidOut
{
    /// <summary><paramref name="json"/> laid out, with a line's end after it.</summary>
    internal static string Json(JsonNode? json)
    {
        var text = new StringBuilder();
        Write(text, json, 0);
        return text.Append('\n').ToString();
    }

    private static void Write(StringBuilder text, JsonNode? node, int depth)
    {
        switch (node)
        {
            case JsonObject fields:
                Object(text, fields, depth);
                break;
            case JsonArray values:
                Array(text, values, depth);
                break;
            case null:
                text.Append("null");
                break;
            default:
                Value(text, (JsonValue)node);
                break;
        }
    }

    private static void Object(StringBuilder text, JsonObject fields, int depth)
    {
        if (fields.Count == 0)
        {
            text.Append("{ }");
            return;
        }
        var inner = new string(' ', 2 * (depth + 1));
        text.Append("{\n");
        var first = true;
        foreach (var (name, value) in fields)
        {
            text.Append(first ? "" : ",\n").Append(inner);
            Quoted(text, name);
            text.Append(" : ");
            Write(text, value, depth + 1);
            first = false;
        }
        text.Append('\n').Append(' ', 2 * depth).Append('}');
    }

    private static void Array(StringBuilder text, JsonArray values, int depth)
    {
        if (values.Count == 0)
        {
            text.Append("[ ]");
            return;
        }
        text.Append("[ ");
        for (var at = 0; at < values.Count; at++)
        {
            text.Append(at == 0 ? "" : ", ");
            Write(text, values[at], depth);
        }
        text.Append(" ]");
    }

    private static void Value(StringBuilder text, JsonValue value)
    {
        if (value.TryGetValue<string>(out var said))
        {
            Quoted(text, said);
            return;
        }
        text.Append(value.ToJsonString());
    }

    /// <summary><paramref name="said"/> as a JSON string, escaping only what JSON needs, as Jackson does.</summary>
    private static void Quoted(StringBuilder text, string said)
    {
        text.Append('"');
        foreach (var character in said)
        {
            text.Append(character switch
            {
                '"' => "\\\"",
                '\\' => "\\\\",
                '\n' => "\\n",
                '\r' => "\\r",
                '\t' => "\\t",
                '\b' => "\\b",
                '\f' => "\\f",
                < ' ' => "\\u" + ((int)character).ToString("X4", CultureInfo.InvariantCulture),
                _ => character.ToString(),
            });
        }
        text.Append('"');
    }
}
