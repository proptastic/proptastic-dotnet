using System;
using System.Text.RegularExpressions;

namespace Proptastic.Portable;

/// <summary>
/// .NET's mark for a regex made at compile time, which .NET Standard 2.1 lacks: the library's own
/// generator, Proptastic.Portable.Generators, makes each marked method's regex there.
/// </summary>
/// <param name="pattern">The pattern.</param>
/// <param name="options">Its options.</param>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
internal sealed class GeneratedRegexAttribute(string pattern, RegexOptions options = RegexOptions.None) : Attribute
{
    /// <summary>The pattern.</summary>
    public string Pattern { get; } = pattern;

    /// <summary>Its options.</summary>
    public RegexOptions Options { get; } = options;
}
