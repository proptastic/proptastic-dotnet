using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Proptastic.Json;

/// <summary>
/// Reads JSON text, RFC 8259's and nothing looser, as <see cref="JsonNode"/>s: a number kept as
/// its text, so a manifest read and written again is the same bytes.
/// </summary>
internal sealed class JsonReader
{
    private readonly string text;
    private int at;

    private JsonReader(string text) => this.text = text;

    /// <summary><paramref name="text"/> as the one value it holds; it throws a <see cref="JsonException"/> where it isn't one.</summary>
    internal static JsonNode? Read(string text)
    {
        var reader = new JsonReader(text);
        var value = reader.Value();
        reader.Space();
        return reader.at == text.Length ? value : throw reader.Wrong("more after the value");
    }

    private JsonNode? Value()
    {
        Space();
        if (at >= text.Length)
        {
            throw Wrong("no value");
        }
        return text[at] switch
        {
            '{' => Object(),
            '[' => Array(),
            '"' => new JsonValue(JsonValue.Shape.Text, String()),
            't' => Word("true"),
            'f' => Word("false"),
            'n' => Null(),
            _ => Number(),
        };
    }

    private JsonObject Object()
    {
        at++;
        var members = new JsonObject();
        if (Next() == '}')
        {
            at++;
            return members;
        }
        while (true)
        {
            Member(members);
            var after = Next();
            at++;
            if (after == '}')
            {
                return members;
            }
            if (after != ',')
            {
                throw Wrong("no ',' or '}' after a member");
            }
        }
    }

    /// <summary>Reads a member, its name, a colon and its value, into <paramref name="members"/>.</summary>
    private void Member(JsonObject members)
    {
        Space();
        var name = at < text.Length && text[at] == '"' ? String() : throw Wrong("no member name");
        if (Next() != ':')
        {
            throw Wrong("no ':' after a member name");
        }
        at++;
        members[name] = Value();
    }

    private JsonArray Array()
    {
        at++;
        var items = new List<JsonNode?>();
        if (Next() == ']')
        {
            at++;
            return new JsonArray([.. items]);
        }
        while (true)
        {
            items.Add(Value());
            var after = Next();
            at++;
            if (after == ']')
            {
                return new JsonArray([.. items]);
            }
            if (after != ',')
            {
                throw Wrong("no ',' or ']' after an item");
            }
        }
    }

    private string String()
    {
        at++;
        var read = new StringBuilder();
        while (at < text.Length && text[at] != '"')
        {
            var unit = text[at++];
            if (unit < ' ')
            {
                throw Wrong("a control character in a string");
            }
            read.Append(unit == '\\' ? Escaped() : unit);
        }
        if (at >= text.Length)
        {
            throw Wrong("a string with no end");
        }
        at++;
        return read.ToString();
    }

    private char Escaped()
    {
        var escape = at < text.Length ? text[at++] : throw Wrong("an escape with no end");
        return escape switch
        {
            '"' or '\\' or '/' => escape,
            'b' => '\b',
            'f' => '\f',
            'n' => '\n',
            'r' => '\r',
            't' => '\t',
            'u' when at + 4 <= text.Length && ushort.TryParse(text.AsSpan(at, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var unit) => Hex(unit),
            _ => throw Wrong("an escape JSON hasn't"),
        };
    }

    private char Hex(ushort unit)
    {
        at += 4;
        return (char)unit;
    }

    private JsonValue Word(string word) =>
        string.CompareOrdinal(text, at, word, 0, word.Length) == 0
            ? new JsonValue(JsonValue.Shape.Literal, Took(word.Length))
            : throw Wrong("a word JSON hasn't");

    private JsonNode? Null()
    {
        _ = Word("null");
        return null;
    }

    private JsonValue Number()
    {
        var start = at;
        Optional('-');
        if (Optional('0'))
        {
            // a leading 0 is the whole number's only digit
        }
        else if (!Digits())
        {
            throw Wrong("a value JSON hasn't");
        }
        if (Optional('.') && !Digits())
        {
            throw Wrong("a number with no digits after its point");
        }
        if (Optional('e') || Optional('E'))
        {
            _ = Optional('+') || Optional('-');
            if (!Digits())
            {
                throw Wrong("a number with no digits in its exponent");
            }
        }
        return new JsonValue(JsonValue.Shape.Literal, text[start..at]);
    }

    private bool Optional(char wanted)
    {
        if (at < text.Length && text[at] == wanted)
        {
            at++;
            return true;
        }
        return false;
    }

    private bool Digits()
    {
        var start = at;
        while (at < text.Length && text[at] is >= '0' and <= '9')
        {
            at++;
        }
        return at > start;
    }

    private string Took(int length)
    {
        at += length;
        return text.Substring(at - length, length);
    }

    private char Next()
    {
        Space();
        return at < text.Length ? text[at] : '\0';
    }

    private void Space()
    {
        while (at < text.Length && text[at] is ' ' or '\t' or '\n' or '\r')
        {
            at++;
        }
    }

    private JsonException Wrong(string what) => new($"not JSON: {what} at {at}");
}
