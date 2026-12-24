using System;
using System.ComponentModel;

namespace Proptastic.Search;

/// <summary>
/// What code rewritten for coverage calls at each comparison (decision 71). While a search runs
/// it keeps what an input's first comparisons compared with, which the search reads after each
/// input and tries as values: the magic number or string a branch waits for. A comparison with a
/// constant keeps the constant alone, as the input's own side changes from one input to the next;
/// one of two values the code worked out keeps both. A comparison whose sides are equal keeps
/// nothing, as it waits for nothing. The string calls do what the call they replace did. Off a
/// search nothing is kept. Only code rewritten for coverage calls it: it isn't the API, and may
/// change in any release. Each is named for what it stands in for, as Java's are: <c>Icmp</c> and
/// <c>Lcmp</c> for a comparison of two ints or longs, with <c>Constant</c> where one is a constant.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class Compares
{
    /// <summary>How many comparisons one input keeps of each kind, numbers and strings: its first.</summary>
    internal const int Table = 64;

    private static readonly long[] Numbers = new long[Table * 2];
    private static readonly string[] Texts = new string[Table];
    private static volatile bool keeping;
    private static int numbers;
    private static int compared;
    private static int texts;

    /// <summary>Two ints the code worked out, about to be compared.</summary>
    public static void Icmp(int left, int right)
    {
        if (keeping && left != right)
        {
            Both(left, right);
        }
    }

    /// <summary>An int about to be compared with the constant <paramref name="constant"/>: the constant kept alone.</summary>
    public static void IcmpConstant(int left, int constant)
    {
        if (keeping && left != constant)
        {
            Constant(constant);
        }
    }

    /// <summary>Two longs the code worked out, about to be compared.</summary>
    public static void Lcmp(long left, long right)
    {
        if (keeping && left != right)
        {
            Both(left, right);
        }
    }

    /// <summary>A long about to be compared with the constant <paramref name="constant"/>: the constant kept alone.</summary>
    public static void LcmpConstant(long left, long constant)
    {
        if (keeping && left != constant)
        {
            Constant(constant);
        }
    }

    /// <summary>In place of <c>text == other</c> and <c>string.Equals(text, other)</c>, <c>string.op_Equality</c> in the IL.</summary>
    public static bool Equality(string? text, string? other)
    {
        var equal = string.Equals(text, other, StringComparison.Ordinal);
        Text(equal, other);
        return equal;
    }

    /// <summary>In place of <c>text != other</c>, <c>string.op_Inequality</c> in the IL.</summary>
    public static bool Inequality(string? text, string? other) => !Equality(text, other);

    /// <summary>In place of <c>text.Equals(other)</c>, which throws where <paramref name="text"/> is null, as it did.</summary>
    public static bool Equals(string text, string? other)
    {
        var equal = text.Equals(other, StringComparison.Ordinal);
        Text(equal, other);
        return equal;
    }

    private static void Text(bool equal, string? other)
    {
        if (keeping && !equal && other is not null && texts < Table)
        {
            Texts[texts++] = other;
        }
    }

    private static void Both(long left, long right)
    {
        if (compared++ < Table)
        {
            Numbers[numbers++] = left;
            Numbers[numbers++] = right;
        }
    }

    private static void Constant(long constant)
    {
        if (compared++ < Table)
        {
            Numbers[numbers++] = constant;
        }
    }

    /// <summary>Keeps comparisons from now, or stops, forgetting any kept before: an input runs.</summary>
    internal static void Keep(bool on)
    {
        Array.Clear(Numbers);
        Array.Clear(Texts);
        (numbers, compared, texts) = (0, 0, 0);
        keeping = on;
    }

    /// <summary>The numbers compared with since the last <see cref="Keep"/>, in the order they were.</summary>
    internal static ReadOnlySpan<long> KeptNumbers => Numbers.AsSpan(0, numbers);

    /// <summary>The strings compared with since the last <see cref="Keep"/>, in the order they were.</summary>
    internal static ReadOnlySpan<string> KeptTexts => Texts.AsSpan(0, texts);
}
