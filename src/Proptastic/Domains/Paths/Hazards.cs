using System;
using System.Collections.Generic;
using System.Linq;

namespace Proptastic;

/// <summary>
/// A hostile name <c>Paths()</c> draws (decision 120), each a rule, never a list: one name of a
/// path that a file system reads as another name, or as no name at all.
/// </summary>
internal enum Hazard
{
    /// <summary><c>..</c>, the folder above: a path that climbs out of where it's put.</summary>
    DotDot,

    /// <summary><c>.git</c> in another case, <c>.Git</c> first: the same folder where case is ignored.</summary>
    GitCase,

    /// <summary>
    /// <c>.git</c> with one code point HFS+ ignores in a name, a zero-width non-joiner first,
    /// before any of its characters or after them all: <c>.git</c> to macOS.
    /// </summary>
    GitIgnorable,

    /// <summary><c>git~1</c>, the 8.3 short name NTFS gives <c>.git</c>, in any case.</summary>
    GitShort,

    /// <summary>
    /// A Windows device name, <c>CON</c> first, in capitals or lower case, and sometimes an
    /// extension, <c>CON.txt</c>, which Windows reads as the device all the same.
    /// </summary>
    Device,

    /// <summary>The name, or <c>.git</c>, then one to three dots and spaces, <c>a.</c> first, which Windows strips.</summary>
    Trailing,

    /// <summary>
    /// The name, ending in an accented letter, composed as NFC writes it or decomposed as NFD
    /// does, <c>a</c> and an e with an acute accent first: two names to code that compares code
    /// units, one to macOS.
    /// </summary>
    Normalization,

    /// <summary>
    /// The name and another with the profile's other separator between them, <c>a\a</c> first:
    /// one name to POSIX, a folder and a name to Windows.
    /// </summary>
    Separators,

    /// <summary>A name longer than 255 characters, the most POSIX and NTFS allow in a name.</summary>
    Long,
}

/// <summary>
/// A hostile name's choices: the ordinary name's drawn before it, then its own after the choice
/// of hazard.
/// </summary>
internal sealed record HazardSplit(IReadOnlyList<ulong> Name, IReadOnlyList<ulong> Rest)
{
    /// <summary>A hazard's own choices, after a name it doesn't use, which the simplest, <c>a</c>, draws.</summary>
    internal static HazardSplit Unnamed(IReadOnlyList<ulong> rest) => new([0, 0], rest);
}

/// <summary>
/// How each hostile name is drawn: from an ordinary name drawn before it and its own choices, the
/// simplest first; and the choices it draws a name from.
/// </summary>
internal static class Hazards
{
    /// <summary>The longest name POSIX's <c>NAME_MAX</c> and NTFS allow, in characters.</summary>
    internal const int Longest = 255;

    /// <summary>Windows's device names, which are the device in any folder and with any extension.</summary>
    internal static readonly string[] Devices =
    [
        "CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8",
        "COM9", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    ];

    /// <summary>
    /// The code points HFS+ leaves out when it compares names, each a format character: the
    /// zero-width non-joiner and joiner, the directional marks, embeddings and overrides, the
    /// deprecated format characters and the zero-width no-break space.
    /// </summary>
    internal static readonly char[] Ignorables =
    [
        '\u200C', '\u200D', '\u200E', '\u200F', '\u202A', '\u202B', '\u202C', '\u202D',
        '\u202E', '\u206A', '\u206B', '\u206C', '\u206D', '\u206E', '\u206F', '\uFEFF',
    ];

    /// <summary>Accented letters as NFC writes them, each one code point.</summary>
    internal static readonly string[] Composed = ["\u00E9", "\u00FC", "\u00F1", "\u00E5"];

    /// <summary>The same letters as NFD writes them, a letter and a combining mark.</summary>
    internal static readonly string[] Decomposed = ["e\u0301", "u\u0308", "n\u0303", "a\u030A"];

    /// <summary>How many characters past one more than <see cref="Longest"/> a long name may have.</summary>
    private const ulong LongExtra = 44;

    /// <summary>The folder every hazard on <c>.git</c> disguises.</summary>
    private const string Git = ".git";

    /// <summary>The 8.3 short name NTFS gives <c>.git</c>.</summary>
    private const string GitShort = "git~1";

    /// <summary>How many ways three letters can be cased.</summary>
    private const ulong GitCases = 8;

    /// <summary>What a trailing run is made of, the dot first.</summary>
    private const string Trailers = ". ";

    /// <summary>The most characters a trailing run has.</summary>
    private const int MostTrailing = 3;

    /// <summary>The hazard's name in the contract's <c>paths.profiles</c>, which the tests hold the rules to.</summary>
    internal static string Word(this Hazard hazard)
    {
        var name = hazard.ToString();
        return char.ToLowerInvariant(name[0]) + name[1..];
    }

    /// <summary>
    /// A name, from <paramref name="name"/>, an ordinary name drawn before it, which only some
    /// hazards use, and <paramref name="other"/>, the separator the profile doesn't join with. The
    /// name comes first, so no hostile name is drawn from fewer choices than the ordinary name
    /// <c>a</c>, which is the simplest.
    /// </summary>
    internal static string Draw(this Hazard hazard, Source source, string name, string other) => hazard switch
    {
        Hazard.DotDot => "..",
        Hazard.GitCase => Cased(Git, 1 + source.Even(GitCases - 2)),
        Hazard.GitIgnorable => IgnoredInGit(source),
        Hazard.GitShort => Cased(GitShort, source.Even(GitCases - 1)),
        Hazard.Device => DeviceOf(source),
        Hazard.Trailing => TrailingOf(source, name),
        Hazard.Normalization => Accented(source, name),
        Hazard.Separators => name + other + OrdinaryNames.NameOf(source),
        _ => LongOf(source),
    };

    /// <summary>The choices <paramref name="hazard"/> draws <paramref name="name"/> from, or null if it can't draw it.</summary>
    internal static HazardSplit? Choices(this Hazard hazard, string name, string other) => hazard switch
    {
        Hazard.DotDot => name == ".." ? HazardSplit.Unnamed([]) : null,
        Hazard.GitCase => CaseOf(Git, name) is { } mask and > 0 ? HazardSplit.Unnamed([mask - 1]) : null,
        Hazard.GitIgnorable => IgnoredInGitChoices(name),
        Hazard.GitShort => CaseOf(GitShort, name) is { } mask ? HazardSplit.Unnamed([mask]) : null,
        Hazard.Device => DeviceChoices(name),
        Hazard.Trailing => TrailingChoices(name),
        Hazard.Normalization => AccentedChoices(name),
        Hazard.Separators => SeparatedChoices(name, other),
        _ => LongChoices(name),
    };

    /// <summary><paramref name="text"/> with its letters in capitals where <paramref name="mask"/>'s bits say, the first lowest.</summary>
    internal static string Cased(string text, ulong mask)
    {
        var letter = 0;
        var cased = new char[text.Length];
        for (var at = 0; at < text.Length; at++)
        {
            var each = text[at];
            var isLetter = char.IsAsciiLetter(each);
            cased[at] = isLetter && ((mask >> letter) & 1) == 1 ? char.ToUpperInvariant(each) : each;
            letter += isLetter ? 1 : 0;
        }
        return new string(cased);
    }

    /// <summary>The mask <see cref="Cased"/> makes <paramref name="name"/> from <paramref name="text"/> with, if any does.</summary>
    private static ulong? CaseOf(string text, string name)
    {
        for (ulong mask = 0; mask < GitCases; mask++)
        {
            if (Cased(text, mask) == name)
            {
                return mask;
            }
        }
        return null;
    }

    /// <summary><c>.git</c> with one of <see cref="Ignorables"/> before any of its characters or after them all.</summary>
    private static string IgnoredInGit(Source source)
    {
        var ignorable = Ignorables[(int)source.Even((ulong)Ignorables.Length - 1)];
        var at = (int)source.Even((ulong)Git.Length);
        return Git[..at] + ignorable + Git[at..];
    }

    /// <summary>The choices <see cref="IgnoredInGit"/> draws <paramref name="name"/> from: which ignorable, and where.</summary>
    private static HazardSplit? IgnoredInGitChoices(string name)
    {
        for (var index = 0; index < Ignorables.Length; index++)
        {
            var at = name.IndexOf(Ignorables[index], StringComparison.Ordinal);
            // What comes before it is the start of `.git`, ASCII, so its code units are its characters.
            if (at >= 0 && name.Remove(at, 1) == Git)
            {
                return HazardSplit.Unnamed([(ulong)index, (ulong)at]);
            }
        }
        return null;
    }

    /// <summary>One of <see cref="Devices"/>, in capitals or lower case, sometimes with an extension.</summary>
    private static string DeviceOf(Source source)
    {
        var device = Devices[(int)source.Even((ulong)Devices.Length - 1)];
        var named = source.Even(1) == 0 ? device : AsciiLower(device);
        return source.Flag(OrdinaryNames.Extension) ? named + "." + OrdinaryNames.ExtensionOf(source) : named;
    }

    /// <summary>The choices <see cref="DeviceOf"/> draws <paramref name="name"/> from.</summary>
    private static HazardSplit? DeviceChoices(string name)
    {
        var dot = name.IndexOf('.', StringComparison.Ordinal);
        var named = dot < 0 ? name : name[..dot];
        var extension = dot < 0 ? null : OrdinaryNames.ExtensionChoices(name[(dot + 1)..]);
        var index = Array.IndexOf(Devices, AsciiUpper(named));
        ulong? cased = named == AsciiUpper(named) ? 0 : named == AsciiLower(named) ? 1 : null;
        if ((dot >= 0 && extension is null) || index < 0 || cased is null)
        {
            return null;
        }
        List<ulong> rest = [(ulong)index, cased.Value];
        rest.AddRange(extension is null ? [0] : [1, .. extension]);
        return HazardSplit.Unnamed(rest);
    }

    /// <summary>The name, or <c>.git</c>, then one to three of <see cref="Trailers"/>.</summary>
    private static string TrailingOf(Source source, string name)
    {
        var stem = source.Even(1) == 0 ? name : Git;
        return stem + OrdinaryNames.Drawn(source, Trailers, MostTrailing);
    }

    /// <summary>The choices <see cref="TrailingOf"/> draws <paramref name="name"/> from.</summary>
    private static HazardSplit? TrailingChoices(string name)
    {
        var stem = name.TrimEnd('.', ' ');
        if (OrdinaryNames.DrawnChoices(name[stem.Length..], Trailers, MostTrailing) is not { } trail)
        {
            return null;
        }
        if (stem == Git)
        {
            return HazardSplit.Unnamed([1, .. trail]);
        }
        return OrdinaryNames.NameChoices(stem) is { } named ? new HazardSplit(named, [0, .. trail]) : null;
    }

    /// <summary>The name, then one of the accented letters, as NFC or NFD writes it.</summary>
    private static string Accented(Source source, string name)
    {
        var letter = (int)source.Even((ulong)Composed.Length - 1);
        var forms = source.Even(1) == 0 ? Composed : Decomposed;
        return name + forms[letter];
    }

    /// <summary>The choices <see cref="Accented"/> draws <paramref name="name"/> from.</summary>
    private static HazardSplit? AccentedChoices(string name)
    {
        var accents = Enumerable.Range(0, Composed.Length)
            .SelectMany(letter => new[] { (letter, 0UL, Composed[letter]), (letter, 1UL, Decomposed[letter]) });
        foreach (var (letter, form, accent) in accents)
        {
            if (name.EndsWith(accent, StringComparison.Ordinal) && OrdinaryNames.NameChoices(name[..^accent.Length]) is { } head)
            {
                return new HazardSplit(head, [(ulong)letter, form]);
            }
        }
        return null;
    }

    /// <summary>The choices a name and another with <paramref name="other"/> between them are drawn from.</summary>
    private static HazardSplit? SeparatedChoices(string name, string other)
    {
        var at = name.IndexOf(other, StringComparison.Ordinal);
        if (at < 0
            || OrdinaryNames.NameChoices(name[..at]) is not { } first
            || OrdinaryNames.NameChoices(name[(at + other.Length)..]) is not { } second)
        {
            return null;
        }
        return new HazardSplit(first, second);
    }

    /// <summary>A name of 256 to 300 of <see cref="OrdinaryNames.Name"/>'s characters.</summary>
    private static string LongOf(Source source)
    {
        var length = (ulong)Longest + 1 + source.Even(LongExtra);
        var drawn = new char[length];
        for (ulong at = 0; at < length; at++)
        {
            drawn[at] = OrdinaryNames.Character(source, OrdinaryNames.Name);
        }
        return new string(drawn);
    }

    /// <summary>The choices <see cref="LongOf"/> draws <paramref name="name"/> from.</summary>
    private static HazardSplit? LongChoices(string name)
    {
        var extra = name.Length - (Longest + 1);
        if (extra < 0 || (ulong)extra > LongExtra)
        {
            return null;
        }
        List<ulong> rest = [(ulong)extra];
        foreach (var each in name)
        {
            if (OrdinaryNames.CharacterChoice(each, OrdinaryNames.Name) is not { } choice)
            {
                return null;
            }
            rest.Add(choice);
        }
        return HazardSplit.Unnamed(rest);
    }

    /// <summary><paramref name="text"/> with its ASCII letters in capitals and nothing else changed.</summary>
    private static string AsciiUpper(string text) => string.Concat(text.Select(each => char.IsAsciiLetterLower(each) ? (char)(each - 32) : each));

    /// <summary><paramref name="text"/> with its ASCII letters in lower case and nothing else changed.</summary>
    private static string AsciiLower(string text) => string.Concat(text.Select(each => char.IsAsciiLetterUpper(each) ? (char)(each + 32) : each));
}
