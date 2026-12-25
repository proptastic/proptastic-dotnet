namespace Proptastic.Portable;

/// <summary>.NET's bit counts, which .NET Standard 2.1 lacks: the ones the library calls.</summary>
internal static class BitOperations
{
    /// <summary>The zero bits above the highest one; 64 for 0.</summary>
    public static int LeadingZeroCount(ulong value)
    {
        var count = 0;
        for (var bit = 63; bit >= 0 && (value >> bit & 1) == 0; bit--)
        {
            count++;
        }
        return count;
    }

    /// <summary>The zero bits below the lowest one; 32 for 0.</summary>
    public static int TrailingZeroCount(int value)
    {
        var count = 0;
        for (var bit = 0; bit < 32 && (value >> bit & 1) == 0; bit++)
        {
            count++;
        }
        return count;
    }
}
