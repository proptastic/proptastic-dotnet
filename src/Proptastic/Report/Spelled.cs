using System;
using System.Collections.Generic;
using System.Linq;

namespace Proptastic.Report;

/// <summary>A value as it's printed: text, items between brackets, or a field's prefix and value.</summary>
internal abstract record Spelled
{
    /// <summary>The value on one line.</summary>
    internal abstract string Flat { get; }

    /// <summary>The value from <paramref name="column"/>, broken over lines where it's wider than <paramref name="width"/>.</summary>
    internal abstract string Rendered(int column, int indent, int width);

    /// <summary>The width <paramref name="text"/> takes: its code points.</summary>
    internal static int Width(string text) => text.EnumerateRunes().Count();
}

/// <summary>A value that's never broken: <c>5</c>, <c>"aaa"</c>.</summary>
internal sealed record Text(string Value) : Spelled
{
    internal override string Flat => Value;

    internal override string Rendered(int column, int indent, int width) => Value;
}

/// <summary>
/// Text spelled only once it's read: a record step's form for an event, which a pass never reads,
/// and which F#'s union spells slowly, so every step drawn would pay for it.
/// </summary>
internal sealed record Deferred : Spelled
{
    private readonly Lazy<string> text;

    /// <summary>Text <paramref name="spell"/> gives, spelled the first time it's read.</summary>
    internal Deferred(Func<string> spell) => text = new(spell);

    internal override string Flat => text.Value;

    internal override string Rendered(int column, int indent, int width) => text.Value;
}

/// <summary>A field: <c>xs = </c>, then its value.</summary>
internal sealed record Field(string Prefix, Spelled Value) : Spelled
{
    internal override string Flat => Prefix + Value.Flat;

    internal override string Rendered(int column, int indent, int width) =>
        Prefix + Value.Rendered(column + Width(Prefix), indent, width);
}

/// <summary>
/// Items between brackets, <paramref name="Separator"/> apart: a comma, <c>[0, 0]</c>, unless
/// said, as F#'s semicolon, <c>[0; 0]</c>.
/// </summary>
internal sealed record Items(string Open, IReadOnlyList<Spelled> Each, string Close, string Separator = ", ") : Spelled
{
    internal override string Flat => Open + string.Join(Separator, Each.Select(item => item.Flat)) + Close;

    internal override string Rendered(int column, int indent, int width)
    {
        var flat = Flat;
        if (column + Width(flat) <= width || Each.Count == 0)
        {
            return flat;
        }
        return Each is [var only] ? Only(only, column, indent, width) : Broken(indent, width);
    }

    private string Only(Spelled only, int column, int indent, int width) => only switch
    {
        Text => Flat,
        Field => Broken(indent, width),
        _ => Open + only.Rendered(column + Width(Open), indent, width) + Close,
    };

    /// <summary>
    /// Each item on a line of its own, four spaces in, then the close where the open's line
    /// starts, the space a record's braces have inside them on one line dropped. Each but the last ends with its separator, a comma or a semicolon, and the last too between
    /// brackets or braces, as C# and F# take one there; a call's or a tuple's parentheses don't, so the line still compiles.
    /// </summary>
    private string Broken(int indent, int width)
    {
        var inner = indent + 4;
        var pad = new string(' ', inner);
        var separator = Separator.TrimEnd();
        var last = Close.EndsWith(')') ? "" : separator;
        var lines = Each.Select((item, place) => "\n" + pad + item.Rendered(inner, inner, width) + (place < Each.Count - 1 ? separator : last));
        return Open.TrimEnd() + string.Concat(lines) + "\n" + new string(' ', indent) + Close.TrimStart();
    }
}

/// <summary>
/// A constructor's call and the object initializer after it, a space apart, <c>new Loaded("a") { Level = 1 }</c>:
/// the initializer goes on from where the call ends, though that's over lines.
/// </summary>
internal sealed record Initialized(Spelled Made, Items Initializer) : Spelled
{
    internal override string Flat => Made.Flat + " " + Initializer.Flat;

    internal override string Rendered(int column, int indent, int width)
    {
        var made = Made.Rendered(column, indent, width);
        var broken = made.LastIndexOf('\n');
        var end = broken < 0 ? column + Width(made) : Width(made[(broken + 1)..]);
        return made + " " + Initializer.Rendered(end + 1, indent, width);
    }
}
