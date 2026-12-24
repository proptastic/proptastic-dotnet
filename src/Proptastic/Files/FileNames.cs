using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Proptastic.Files;

/// <summary>
/// The name of a file or folder kept for a property, made from its id or its corpus key
/// (decision 90): a readable part, <c>-</c>, and 8 hex digits of the id's hash, so a name is
/// safe on every system and no other property's. <c>Bank.AccountTests#Keeps_the_total</c> is
/// <c>Bank.AccountTests_Keeps_the_total-1a2b3c4d</c>.
/// </summary>
internal static class FileNames
{
    /// <summary>The most characters of the id the readable part keeps, from its end.</summary>
    private const int Readable = 80;

    /// <summary>Names Windows keeps for devices, which a name's text before its first dot may not be.</summary>
    private static readonly string[] Devices =
    [
        "CON", "PRN", "AUX", "NUL",
        .. Enumerable.Range(0, 10).Select(number => $"COM{number}"),
        .. Enumerable.Range(0, 10).Select(number => $"LPT{number}"),
    ];

    /// <summary>The name of what's kept for the property whose id or corpus key is <paramref name="id"/>.</summary>
    internal static string Of(string id) => Safe(id) + "-" + Hex(id, 4);

    /// <summary>
    /// The first <paramref name="bytes"/> bytes of the SHA-256 of <paramref name="text"/>'s UTF-8
    /// bytes, in lower-case hex: what names, ids and corpus entries are worked from.
    /// </summary>
    internal static string Hex(string text, int bytes) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)).AsSpan(0, bytes));

    /// <summary>
    /// The id's readable part: each code point but an ASCII letter, digit, <c>.</c>, <c>_</c> or
    /// <c>-</c> as <c>_</c>, its last 80 characters, and <c>_</c> before it where it would be
    /// empty, hidden, an option or a device's name.
    /// </summary>
    private static string Safe(string id)
    {
        var kept = new StringBuilder();
        foreach (var rune in id.EnumerateRunes())
        {
            kept.Append(rune.IsAscii && (char.IsAsciiLetterOrDigit((char)rune.Value) || rune.Value is '.' or '_' or '-')
                ? (char)rune.Value
                : '_');
        }
        var readable = kept.Length > Readable ? kept.ToString(kept.Length - Readable, Readable) : kept.ToString();
        return NeedsLead(readable) ? "_" + readable : readable;
    }

    private static bool NeedsLead(string readable)
    {
        if (readable.Length == 0 || readable[0] is '.' or '-')
        {
            return true;
        }
        var beforeDot = readable.Split('.')[0];
        return Devices.Contains(beforeDot, StringComparer.OrdinalIgnoreCase);
    }
}
