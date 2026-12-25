using System.Collections.Generic;
using System.Text;

namespace Proptastic;

/// <summary>
/// The ordinary names <c>Paths()</c> joins (decision 120): one to eight lower-case letters,
/// digits, hyphens and underscores, sometimes with an extension of one to three letters. Each is
/// drawn character by character, the first from <c>a</c>, so a name shrinks toward <c>a</c>; and
/// each says the choices it's drawn from, so an edge can say its plain path's.
/// </summary>
internal static class OrdinaryNames
{
    /// <summary>What a name is made of, in order: the first is the simplest.</summary>
    internal const string Name = "abcdefghijklmnopqrstuvwxyz0123456789-_";

    /// <summary>How often an ordinary name has an extension.</summary>
    internal const double Extension = 0.3;

    /// <summary>What an extension is made of.</summary>
    private const string Letters = "abcdefghijklmnopqrstuvwxyz";

    /// <summary>The most characters a name has.</summary>
    private const int MostName = 8;

    /// <summary>The most letters an extension has.</summary>
    private const int MostExtension = 3;

    /// <summary>How often a name grows by another character.</summary>
    private const double Longer = 0.5;

    /// <summary>A name, without an extension.</summary>
    internal static string NameOf(Source source) => Drawn(source, Name, MostName);

    /// <summary>An extension's letters, without its dot.</summary>
    internal static string ExtensionOf(Source source) => Drawn(source, Letters, MostExtension);

    /// <summary>One of <paramref name="alphabet"/>'s characters, its first the simplest.</summary>
    internal static char Character(Source source, string alphabet) => alphabet[(int)source.Even((ulong)alphabet.Length - 1)];

    /// <summary>One to <paramref name="most"/> characters of <paramref name="alphabet"/>, each past the first after a flag.</summary>
    internal static string Drawn(Source source, string alphabet, int most)
    {
        var drawn = new StringBuilder().Append(Character(source, alphabet));
        while (drawn.Length < most && source.Flag(Longer))
        {
            drawn.Append(Character(source, alphabet));
        }
        return drawn.ToString();
    }

    /// <summary>The choices <see cref="NameOf"/> draws <paramref name="text"/> from, or null if it can't.</summary>
    internal static List<ulong>? NameChoices(string text) => DrawnChoices(text, Name, MostName);

    /// <summary>The choices <see cref="ExtensionOf"/> draws <paramref name="text"/> from, or null if it can't.</summary>
    internal static List<ulong>? ExtensionChoices(string text) => DrawnChoices(text, Letters, MostExtension);

    /// <summary>The choice <see cref="Character"/> draws <paramref name="each"/> from, or null if <paramref name="alphabet"/> hasn't it.</summary>
    internal static ulong? CharacterChoice(char each, string alphabet) =>
        alphabet.IndexOf(each, System.StringComparison.Ordinal) is var at and >= 0 ? (ulong)at : null;

    /// <summary>The choices <see cref="Drawn"/> draws <paramref name="text"/> from, or null if it can't.</summary>
    internal static List<ulong>? DrawnChoices(string text, string alphabet, int most)
    {
        if (text.Length == 0 || text.Length > most)
        {
            return null;
        }
        var choices = new List<ulong>();
        for (var at = 0; at < text.Length; at++)
        {
            if (at > 0)
            {
                choices.Add(1);
            }
            if (CharacterChoice(text[at], alphabet) is not { } choice)
            {
                return null;
            }
            choices.Add(choice);
        }
        if (text.Length < most)
        {
            choices.Add(0);
        }
        return choices;
    }
}
