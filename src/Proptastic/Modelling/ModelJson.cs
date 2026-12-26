using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Text;
using Proptastic.Report;

namespace Proptastic.Modelling;

/// <summary>
/// A JSON value as a model's protocol carries it (decision 33; the <c>modelJson</c> binding, E15):
/// whole numbers exact at any size, as their digits; other numbers 64-bit floating point; an
/// object's members in the order written; and a set, written as an array but compared as a set.
/// </summary>
internal abstract record ModelJson
{
    internal static readonly ModelJson Null = new Literal("null");

    /// <summary>The value as a line of the protocol: compact JSON, nothing between its parts.</summary>
    internal string Line => Written(",", ":");

    /// <summary>The value as a failure shows it to people: JSON, with a space after each comma and colon.</summary>
    internal string Shown => Written(", ", ": ");

    internal abstract string Written(string comma, string colon);

    /// <summary>The text of a string, or the value written as JSON when it isn't one.</summary>
    internal string Text => this is Str text ? text.Value : Line;

    /// <summary>The items of an array or set, none when this isn't one.</summary>
    internal IReadOnlyList<ModelJson> Items => this switch
    {
        Arr array => array.Each,
        SetOf set => set.Each,
        _ => [],
    };

    /// <summary>The member <paramref name="name"/> of an object, if this is one and has it: the last, where one is given twice.</summary>
    internal ModelJson? this[string name] =>
        this is Obj obj ? obj.Members.LastOrDefault(member => member.Name == name).Value : null;

    /// <summary>
    /// Whether the model's answer, <paramref name="said"/> as read, is the code's, this as written
    /// (decision 33): equal, but where the code's is a set, the model's array holds the same
    /// members in any order, each counting once; an object's members compared by name, whatever
    /// their order; and two numbers that aren't one, <c>NaN</c>, the same answer.
    /// </summary>
    internal bool Allows(ModelJson said) => (said, this) switch
    {
        (Arr or SetOf, SetOf members) =>
            said.Items.All(item => members.Each.Any(member => member.Allows(item)))
            && members.Each.All(member => said.Items.Any(member.Allows)),
        (Arr items, Arr codes) => items.Each.Count == codes.Each.Count && items.Each.Zip(codes.Each).All(pair => pair.Second.Allows(pair.First)),
        (Obj members, Obj fields) =>
            members.Members.Select(member => member.Name).ToHashSet().SetEquals(fields.Members.Select(field => field.Name))
            && fields.Members.All(field => said[field.Name] is { } member && this[field.Name] is { } wanted && wanted.Allows(member)),
        (Float one, Float other) => BitConverter.DoubleToInt64Bits(one.Value) == BitConverter.DoubleToInt64Bits(other.Value)
            || (double.IsNaN(one.Value) && double.IsNaN(other.Value)),
        _ => said.Line == Line,
    };

    /// <summary>
    /// <paramref name="text"/> as a JSON string: quoted, with <c>"</c>, <c>\</c>, the line breaks and
    /// tab escaped, and what a reader couldn't see as <c>\u</c> and its UTF-16 code units
    /// (decision 101), as every edition writes a model's string.
    /// </summary>
    internal static string Quoted(string text)
    {
        var quoted = new StringBuilder("\"");
        for (var place = 0; place < text.Length; place++)
        {
            var paired = char.IsHighSurrogate(text[place]) && place + 1 < text.Length && char.IsLowSurrogate(text[place + 1]);
            var unit = paired ? text.Substring(place, 2) : text[place].ToString();
            place += paired ? 1 : 0;
            quoted.Append(Escaped(unit));
        }
        return quoted.Append('"').ToString();
    }

    /// <summary>One character, a pair of surrogates or one alone, as a JSON string holds it.</summary>
    private static string Escaped(string unit) => unit switch
    {
        "\"" => "\\\"",
        "\\" => "\\\\",
        "\n" => "\\n",
        "\r" => "\\r",
        "\t" => "\\t",
        [var alone] when char.IsSurrogate(alone) => Units(unit),
        _ when Escaping.Escaped(char.ConvertToUtf32(unit, 0)) => Units(unit),
        _ => unit,
    };

    private static string Units(string unit) =>
        string.Concat(unit.Select(code => "\\u" + ((int)code).ToString("x4", CultureInfo.InvariantCulture)));

    /// <summary><c>null</c>, <c>true</c> or <c>false</c>.</summary>
    internal sealed record Literal(string Value) : ModelJson
    {
        internal override string Written(string comma, string colon) => Value;
    }

    /// <summary>A whole number, exact.</summary>
    internal sealed record Whole(BigInteger Value) : ModelJson
    {
        internal override string Written(string comma, string colon) => Value.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>A floating point number.</summary>
    internal sealed record Float(double Value) : ModelJson
    {
        internal override string Written(string comma, string colon) => Floats.Written(Value);
    }

    internal sealed record Str(string Value) : ModelJson
    {
        internal override string Written(string comma, string colon) => Quoted(Value);
    }

    internal sealed record Arr(IReadOnlyList<ModelJson> Each) : ModelJson
    {
        internal override string Written(string comma, string colon) =>
            "[" + string.Join(comma, Each.Select(item => item.Written(comma, colon))) + "]";
    }

    /// <summary>What was marked a set: written as an array, compared as a set.</summary>
    internal sealed record SetOf(IReadOnlyList<ModelJson> Each) : ModelJson
    {
        internal override string Written(string comma, string colon) =>
            "[" + string.Join(comma, Each.Select(item => item.Written(comma, colon))) + "]";
    }

    internal sealed record Obj(IReadOnlyList<(string Name, ModelJson Value)> Members) : ModelJson
    {
        internal override string Written(string comma, string colon) =>
            "{" + string.Join(comma, Members.Select(member => Quoted(member.Name) + colon + member.Value.Written(comma, colon))) + "}";
    }

    internal static ModelJson Of(bool value) => new Literal(value ? "true" : "false");
}

/// <summary>
/// A floating point number as every edition writes one to a model: the fewest digits that read
/// back as it, always with a point or an exponent, so it's read back as floating point; in an
/// exponent's form, <c>1e16</c> or <c>1.5e-5</c>, below 10⁻⁴ and from 10¹⁶; <c>NaN</c>, and
/// <c>Infinity</c> as Java spells it.
/// </summary>
internal static class Floats
{
    internal static string Written(double value)
    {
        if (double.IsNaN(value))
        {
            return "NaN";
        }
        var sign = double.IsNegative(value) ? "-" : "";
        if (double.IsInfinity(value))
        {
            return sign + "Infinity";
        }
        if (value == 0)
        {
            return sign + "0.0";
        }
        return sign + Unsigned(Math.Abs(value));
    }

    /// <summary><paramref name="magnitude"/>, finite and above 0, written: in an exponent's form below 10⁻⁴ and from 10¹⁶.</summary>
    private static string Unsigned(double magnitude)
    {
        var (digits, exponent) = Shortest(magnitude);
        if (magnitude < 1e-4 || magnitude >= 1e16)
        {
            return digits[..1] + (digits.Length > 1 ? "." + digits[1..] : "") + "e" + exponent.ToString(CultureInfo.InvariantCulture);
        }
        var padded = digits.PadRight(Math.Max(digits.Length, exponent + 1), '0');
        if (exponent < 0)
        {
            return "0." + new string('0', -exponent - 1) + digits;
        }
        var fraction = padded[(exponent + 1)..];
        return padded[..(exponent + 1)] + "." + (fraction.Length == 0 ? "0" : fraction);
    }

    /// <summary>A number's shortest digits, and the power of ten its first digit stands at: 1234.5 is <c>12345</c> at 3.</summary>
    private static (string Digits, int Exponent) Shortest(double magnitude)
    {
        var shortest = Floating.RoundTrip(magnitude);
        var parts = shortest.Split('E');
        var power = parts.Length > 1 ? int.Parse(parts[1], CultureInfo.InvariantCulture) : 0;
        var whole = parts[0].Split('.');
        var fraction = whole.Length > 1 ? whole[1] : "";
        if (whole[0] != "0")
        {
            return ((whole[0] + fraction).TrimEnd('0') is { Length: > 0 } digits ? digits : "0", whole[0].Length - 1 + power);
        }
        var zeros = fraction.Length - fraction.TrimStart('0').Length;
        return (fraction.TrimStart('0').TrimEnd('0'), -zeros - 1 + power);
    }
}
