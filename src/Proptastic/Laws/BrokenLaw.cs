using System;

namespace Proptastic;

/// <summary>A law that three values broke: its name, then what broke it, <c>hash: a.Equals(b), but …</c>.</summary>
// Internal: a test that catches what a law throws catches the property's failure, which holds it.
[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1064", Justification = "Only ever the inner exception of a property's failure")]
[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1032", Justification = "Made only with a law's name and what broke it")]
internal sealed class BrokenLaw(string law, string what, Exception? cause = null) : Exception($"{law}: {what}", cause)
{
    /// <summary>The names a law's three values are shown by, in order.</summary>
    internal static readonly string[] Names = ["a", "b", "c"];

    /// <summary>Each pair of the three, by place: <c>a</c> and <c>b</c>, <c>b</c> and <c>c</c>, <c>a</c> and <c>c</c>.</summary>
    internal static readonly (int One, int Other)[] Pairs = [(0, 1), (1, 2), (0, 2)];
}
