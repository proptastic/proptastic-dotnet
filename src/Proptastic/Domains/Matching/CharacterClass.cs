using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Proptastic;

/// <summary>
/// Characters a regular expression's class holds, as .NET's own engine reads it: so <c>\d</c>,
/// <c>\w</c>, <c>.</c> and a bracketed class hold what they hold in .NET. A class holds UTF-16
/// units, so its characters are those of the Basic Multilingual Plane, the surrogates aside. A
/// small class draws each as likely as another, the simplest in strings' order first; one that
/// holds most of what a class can, such as <c>.</c> or <c>[^"]</c>, draws a character as
/// <c>Strings()</c> does and takes the first it holds from there in strings' order; any other draws
/// evenly by code point (decision 42).
/// </summary>
internal sealed class CharacterClass : Domain<char>
{
    /// <summary>A class this small is drawn evenly from its characters, simplest first.</summary>
    private const int Listed = 4096;

    /// <summary>Every character a class can hold: the Basic Multilingual Plane but the surrogates.</summary>
    private static readonly string[] Every =
        [.. Enumerable.Range(0, 0x10000).Where(point => point is < 0xD800 or > 0xDFFF).Select(point => ((char)point).ToString())];

    /// <summary>A class that holds this many holds most of what one can, so it leans as <c>Strings()</c> does.</summary>
    private static readonly int MostOfAll = Every.Length / 2;

    private static readonly ConcurrentDictionary<string, CharacterClass> Read = new(StringComparer.Ordinal);

    /// <summary>Its characters, by code point.</summary>
    private readonly char[] characters;

    /// <summary>A small class's characters, simplest first; null for a larger one.</summary>
    private readonly char[]? listed;

    private CharacterClass(char[] characters)
    {
        this.characters = characters;
        listed = characters.Length <= Listed ? [.. characters.OrderBy(each => StringOrder.PlaceOf(new Rune(each)))] : null;
    }

    internal override string Shape => "a class";

    /// <summary>How many characters it holds.</summary>
    internal int Count => characters.Length;

    /// <summary>The class of the one character <paramref name="literal"/>.</summary>
    internal static CharacterClass Single(char literal) => Read.GetOrAdd(literal.ToString(), _ => new([literal]));

    /// <summary>The characters <paramref name="atom"/>, a class's text such as <c>[a-z]</c>, <c>\w</c> or <c>.</c>, matches in .NET.</summary>
    internal static CharacterClass Of(string atom) => Read.GetOrAdd(atom, text =>
    {
        var matches = new Regex($@"\A(?:{text})\z", RegexOptions.CultureInvariant);
        return new([.. Every.Where(one => matches.IsMatch(one)).Select(one => one[0])]);
    });

    /// <summary>One character: from a listed class evenly; from one of most of them as strings lean; else evenly by code point.</summary>
    public override char Draw(Source source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (listed is not null)
        {
            return listed[(int)source.Even((ulong)listed.Length - 1)];
        }
        if (characters.Length >= MostOfAll)
        {
            return FirstFrom(StringOrder.PlaceOf(CodePoints.All.Scalar(source)));
        }
        return characters[(int)source.Choice((ulong)characters.Length - 1)];
    }

    /// <summary>The first character it holds at or after <paramref name="place"/> in strings' order, coming round to the start past the Basic Multilingual Plane.</summary>
    private char FirstFrom(ulong place)
    {
        for (var each = place; each <= StringOrder.Bound; each++)
        {
            var scalar = StringOrder.ScalarAt(each);
            if (!scalar.IsBmp)
            {
                break;
            }
            if (Holds((char)scalar.Value))
            {
                return (char)scalar.Value;
            }
        }
        return FirstFrom(0);
    }

    private bool Holds(char each) => Array.BinarySearch(characters, each) >= 0;
}
