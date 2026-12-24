using System;
using System.Globalization;
using System.Text;

namespace Proptastic.Report.Spellings;

/// <summary>
/// A <see cref="Rune"/>: shown as the character it is, quoted as a <c>char</c> is, and pinned as
/// <c>new Rune('a')</c> where it's a printable character of the Basic Multilingual Plane, else by
/// its code point, <c>new Rune(0x1F600)</c>.
/// </summary>
internal sealed class RuneSpelling : Spelling<Rune>
{
    protected override Spelled Of(Rune value) =>
        new Text(value.Value == '\'' ? "'\\''" : "'" + Escaping.Quoted(value.ToString())[1..^1].Replace("\\\"", "\"", StringComparison.Ordinal) + "'");

    protected override Spelled Written(Rune value)
    {
        var text = value.ToString();
        var escaped = Escaping.Quoted(text)[1..^1];
        var printable = value.IsBmp && (escaped == text || escaped == "\\\"" || escaped == "\\\\");
        return new Text(printable
            ? $"new Rune({(text == "'" ? "'\\''" : "'" + (text == "\"" ? text : escaped) + "'")})"
            : $"new Rune(0x{value.Value.ToString("X4", CultureInfo.InvariantCulture)})");
    }
}
