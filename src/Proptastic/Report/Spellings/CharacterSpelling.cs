using System;

namespace Proptastic.Report.Spellings;

/// <summary>A <c>char</c> as C# writes one: <c>'a'</c>, <c>'\''</c>, <c>'"'</c>, escaped as a string's characters are.</summary>
internal sealed class CharacterSpelling : Spelling<char>
{
    protected override Spelled Of(char value) =>
        new Text(value == '\'' ? "'\\''" : "'" + Escaping.Quoted(value.ToString())[1..^1].Replace("\\\"", "\"", StringComparison.Ordinal) + "'");

    protected override Spelled Written(char value) => Of(value);
}
