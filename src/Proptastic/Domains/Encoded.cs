using System;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Proptastic;

/// <summary>
/// Byte strings as base64 text, as RFC 4648 writes it: the standard alphabet, padded, unless
/// <see cref="UrlSafe"/> or <see cref="Unpadded"/> says: made by <c>Bytes().InBase64()</c>. Each
/// draw is the encoding of the bytes drawn, so shrinking shrinks the bytes and the text stays canonical.
/// </summary>
public sealed class InBase64 : Domain<string>
{
    private readonly Bytes bytes;
    private readonly Base64 base64;

    internal InBase64(Bytes bytes, Base64 base64) => (this.bytes, this.base64) = (bytes, base64);

    internal override string? Refusal => bytes.Refusal;

    internal override string Shape => $"{bytes.Shape}.InBase64({base64})";

    /// <summary>In the URL-safe alphabet, <c>-</c> and <c>_</c> for <c>+</c> and <c>/</c>, as URLs and JSON Web Tokens write it.</summary>
    /// <returns>The URL-safe text.</returns>
    public InBase64 UrlSafe() => new(bytes, base64 with { UrlSafe = true });

    /// <summary>Without the <c>=</c> that pads the last group to four characters.</summary>
    /// <returns>The unpadded text.</returns>
    public InBase64 Unpadded() => new(bytes, base64 with { Padded = false });

    /// <summary>
    /// Text a strict decoder must refuse, made from drawn bytes in this alphabet: non-zero pad bits
    /// where the last group has them, padding that's wrong, or a group cut off after its first
    /// character, such as <c>A</c> or <c>A=</c>, too few bits for a byte. Many decoders accept some
    /// of it, which is the point: a signature or a hash over the text then differs for the same bytes.
    /// </summary>
    /// <returns>The malformed text.</returns>
    /// <example>
    /// <code>
    /// static bool Canonical(string text)
    /// {
    ///     try
    ///     {
    ///         return Convert.ToBase64String(Convert.FromBase64String(text)) == text;
    ///     }
    ///     catch (FormatException)
    ///     {
    ///         return false;
    ///     }
    /// }
    /// ForAll(Bytes().InBase64().NonCanonical()).Check(text => Assert.False(Canonical(text)));
    /// </code>
    /// </example>
    public Domain<string> NonCanonical() => new NonCanonical(bytes, base64);

    /// <summary>The bytes, then their encoding, which draws nothing.</summary>
    /// <param name="source">The try's choices.</param>
    /// <returns>The text.</returns>
    public override string Draw(Source source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return base64.Encoded(source.Draw(bytes));
    }
}

/// <summary>Byte strings as hex text, two digits a byte, lower case or upper, lower the simplest: made by <c>Bytes().InHex()</c>.</summary>
public sealed class InHex : Domain<string>
{
    private readonly Bytes bytes;

    internal InHex(Bytes bytes) => this.bytes = bytes;

    internal override string? Refusal => bytes.Refusal;

    internal override string Shape => $"{bytes.Shape}.InHex()";

    /// <summary>Text a strict decoder must refuse, made from drawn bytes: their hex and a digit too many.</summary>
    /// <returns>The malformed text.</returns>
    public Domain<string> NonCanonical() => new NonCanonical(bytes, null);

    /// <summary>The bytes, then a flag for upper case, lower the simplest.</summary>
    /// <param name="source">The try's choices.</param>
    /// <returns>The text.</returns>
    public override string Draw(Source source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return Base64.Hex(source.Draw(bytes), source);
    }
}

/// <summary>Encoded text no encoder writes: made by <c>InBase64().NonCanonical()</c> and <c>InHex().NonCanonical()</c>.</summary>
/// <param name="bytes">The bytes the text is made from.</param>
/// <param name="base64">How base64 is written; null for hex.</param>
internal sealed class NonCanonical(Bytes bytes, Base64? base64) : Domain<string>
{
    internal override string? Refusal => bytes.Refusal;

    internal override string Shape => $"{bytes.Shape}.{(base64 is { } said ? $"InBase64({said})" : "InHex()")}.NonCanonical()";

    /// <summary>
    /// The bytes, then what makes their text wrong: in base64, which way it's wrong, of three where
    /// the last group has pad bits and two where it has none, then a cut group's padding; in hex, the case.
    /// </summary>
    public override string Draw(Source source)
    {
        var drawn = source.Draw(bytes);
        return base64 is { } said ? said.Malformed(drawn, source) : Base64.Hex(drawn, source) + "0";
    }
}

/// <summary>Base64 in one of RFC 4648's two alphabets, padded or not.</summary>
internal sealed record Base64(bool UrlSafe = false, bool Padded = true)
{
    /// <summary>RFC 4648's standard base64 alphabet, in index order.</summary>
    private const string Standard = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/";

    /// <summary>RFC 4648's URL-safe base64 alphabet, in index order: <c>-</c> and <c>_</c> for <c>+</c> and <c>/</c>.</summary>
    private const string Url = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_";

    internal string Alphabet => UrlSafe ? Url : Standard;

    /// <summary>How the shape writes it.</summary>
    public override string ToString() => (UrlSafe ? "url" : "standard") + (Padded ? "" : ",unpadded");

    /// <summary>
    /// <paramref name="bytes"/> as this base64 writes them: each group of three bytes four digits,
    /// a last group of one or two bytes two or three, then <c>=</c> to four when padded.
    /// </summary>
    internal string Encoded(byte[] bytes)
    {
        var text = new StringBuilder((bytes.Length + 2) / 3 * 4);
        foreach (var group in bytes.Chunk(3))
        {
            var bits = group.Select((octet, at) => (uint)octet << (16 - (8 * at))).Aggregate(0u, (all, each) => all | each);
            var digits = group.Length + 1;
            for (var place = 0; place < digits; place++)
            {
                text.Append(Alphabet[(int)((bits >> (18 - (6 * place))) & 0b11_1111)]);
            }
            if (Padded)
            {
                text.Append('=', 4 - digits);
            }
        }
        return text.ToString();
    }

    /// <summary>
    /// <paramref name="bytes"/>' text made wrong: a pad bit set, where the last group has some, the
    /// padding wrong, or the last group cut off. An even choice picks, in that order, so a saved
    /// choice keeps its meaning.
    /// </summary>
    internal string Malformed(byte[] bytes, Source source)
    {
        var text = Encoded(bytes);
        var left = bytes.Length % 3;
        ulong way;
        if (left != 0)
        {
            way = source.Even(2);
            if (way == 0)
            {
                return WithPadBit(text, bytes[^1], left);
            }
        }
        else
        {
            way = source.Even(1) + 1;
        }
        return way == 1 ? WrongPadding(text, left) : CutOff(text, left, source);
    }

    /// <summary><paramref name="bytes"/>' hex, two digits a byte, then a flag for upper case.</summary>
    internal static string Hex(byte[] bytes, Source source) =>
        source.Flag(0.5) ? Convert.ToHexString(bytes) : Convert.ToHexStringLower(bytes);

    /// <summary>
    /// <paramref name="text"/> with the first unused bit of its last digit set: that digit is made
    /// from <paramref name="last"/>, the last byte, the last group holding <paramref name="left"/> bytes.
    /// </summary>
    private string WithPadBit(string text, byte last, int left)
    {
        var index = left == 1 ? ((last & 0b11) << 4) | 0b1000 : ((last & 0b1111) << 2) | 0b10;
        var end = text.TrimEnd('=').Length;
        return string.Concat(text.AsSpan(0, end - 1), Alphabet[index].ToString(CultureInfo.InvariantCulture), text.AsSpan(end));
    }

    /// <summary>
    /// <paramref name="text"/>'s padding made wrong: one <c>=</c> short, or, where it has none, one
    /// <c>=</c> where none belongs or one too few or too many where some does.
    /// </summary>
    private static string WrongPadding(string text, int left) =>
        text.EndsWith('=') ? text[..^1] : text + new string('=', left == 2 ? 2 : 1);

    /// <summary>
    /// <paramref name="text"/> with its last group's first digit alone, or, where
    /// <paramref name="left"/> is 0 and its groups are whole, one more digit, the first of either
    /// alphabet; then no padding, one <c>=</c>, or the three that fill the group.
    /// </summary>
    private static string CutOff(string text, int left, Source source)
    {
        var cut = left == 0 ? text + "A" : text[..(text.TrimEnd('=').Length - left)];
        return cut + source.Even(2) switch
        {
            0 => "",
            1 => "=",
            _ => "===",
        };
    }
}
