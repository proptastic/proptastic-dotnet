using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace Proptastic;

// .NET 5 to 10's members the library calls, which .NET Standard 2.1 lacks, as C# 14's extension
// members, so a call reads the same on either and binds here only where .NET Standard has none.
// Each does what .NET's does; where its result is printed or drawn from, exactly.
#pragma warning disable CA1708 // extension blocks share the class's name space

/// <summary>.NET's newer members of the basic types, for .NET Standard 2.1.</summary>
internal static class Shims
{
    [ThreadStatic]
    private static System.Random? random;

    extension(char)
    {
        /// <summary>Whether <paramref name="unit"/> is 0 to 9.</summary>
        public static bool IsAsciiDigit(char unit) => unit is >= '0' and <= '9';

        /// <summary>Whether <paramref name="unit"/> is 0 to 9, A to F or a to f.</summary>
        public static bool IsAsciiHexDigit(char unit) => unit is >= '0' and <= '9' or >= 'A' and <= 'F' or >= 'a' and <= 'f';

        /// <summary>Whether <paramref name="unit"/> is A to Z or a to z.</summary>
        public static bool IsAsciiLetter(char unit) => unit is >= 'A' and <= 'Z' or >= 'a' and <= 'z';

        /// <summary>Whether <paramref name="unit"/> is A to Z.</summary>
        public static bool IsAsciiLetterUpper(char unit) => unit is >= 'A' and <= 'Z';

        /// <summary>Whether <paramref name="unit"/> is a to z.</summary>
        public static bool IsAsciiLetterLower(char unit) => unit is >= 'a' and <= 'z';

        /// <summary>Whether <paramref name="unit"/> is an ASCII letter or digit.</summary>
        public static bool IsAsciiLetterOrDigit(char unit) => unit is >= '0' and <= '9' or >= 'A' and <= 'Z' or >= 'a' and <= 'z';
    }

    extension(string)
    {
        /// <summary><paramref name="text"/> formatted with <paramref name="provider"/>.</summary>
        public static string Create(IFormatProvider? provider, FormattableString text) => text.ToString(provider);

        /// <summary>The three joined.</summary>
        public static string Concat(ReadOnlySpan<char> first, ReadOnlySpan<char> second, ReadOnlySpan<char> third) =>
            new StringBuilder(first.Length + second.Length + third.Length).Append(first).Append(second).Append(third).ToString();
    }

    extension(string text)
    {
        /// <summary>The text with every line ending, CR LF, CR, LF, NEL, LS, PS and FF, as <paramref name="ending"/>.</summary>
        public string ReplaceLineEndings(string ending) =>
            System.Text.RegularExpressions.Regex.Replace(text, "\r\n|[\r\n\f\u0085\u2028\u2029]", ending.Replace("$", "$$", StringComparison.Ordinal));
    }

    extension(StringBuilder builder)
    {
        /// <summary>Appends <paramref name="text"/> formatted with <paramref name="provider"/>.</summary>
        public StringBuilder Append(IFormatProvider? provider, FormattableString text) => builder.Append(text.ToString(provider));
    }

    extension(System.Random)
    {
        /// <summary>A generator for this thread, seeded at random: for seeds and stamps, never for a draw.</summary>
        public static System.Random Shared => random ??= new System.Random(Guid.NewGuid().GetHashCode());
    }

    extension(System.Random generator)
    {
        /// <summary>A number in 0 to <c>long.MaxValue</c>.</summary>
        public long NextInt64()
        {
            var bytes = new byte[8];
            generator.NextBytes(bytes);
            return (long)(BitConverter.ToUInt64(bytes, 0) >> 1);
        }
    }

    extension(Array)
    {
        /// <summary>Sets every element of <paramref name="array"/> to its default.</summary>
        public static void Clear(Array array) => Array.Clear(array, 0, array.Length);
    }

    extension(int)
    {
        /// <summary>Reads <paramref name="text"/> as an int as <paramref name="provider"/> writes one.</summary>
        public static bool TryParse(string? text, IFormatProvider? provider, out int result) =>
            int.TryParse(text, System.Globalization.NumberStyles.Integer, provider, out result);
    }

    extension(Environment)
    {
        /// <summary>This process's id.</summary>
        public static int ProcessId => Process.GetCurrentProcess().Id;
    }

    extension(BitConverter)
    {
        /// <summary>The double's bits.</summary>
        public static ulong DoubleToUInt64Bits(double value) => unchecked((ulong)BitConverter.DoubleToInt64Bits(value));

        /// <summary>The float's bits.</summary>
        public static uint SingleToUInt32Bits(float value) => unchecked((uint)BitConverter.SingleToInt32Bits(value));
    }

    extension(OperatingSystem)
    {
        /// <summary>Whether this is Windows.</summary>
        public static bool IsWindows() => RuntimeInformation.IsOSPlatform(OSPlatform.Windows);
    }

    extension(Directory)
    {
        /// <summary>A new, empty folder in the temporary folder, its name beginning <paramref name="prefix"/>.</summary>
        public static DirectoryInfo CreateTempSubdirectory(string? prefix) =>
            Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), (prefix ?? "") + Path.GetRandomFileName()));
    }

    extension(File)
    {
        /// <summary>Moves <paramref name="from"/> to <paramref name="to"/>, over what's there where <paramref name="overwrite"/> says.</summary>
        public static void Move(string from, string to, bool overwrite)
        {
            if (overwrite && File.Exists(to))
            {
                File.Replace(from, to, null);
                return;
            }
            File.Move(from, to);
        }
    }

    extension(Path)
    {
        /// <summary><paramref name="path"/> without one trailing separator, but a root's.</summary>
        public static string TrimEndingDirectorySeparator(string path) =>
            path.Length > 1 && (path[^1] == Path.DirectorySeparatorChar || path[^1] == Path.AltDirectorySeparatorChar) && Path.GetPathRoot(path) != path
                ? path[..^1]
                : path;
    }

    extension(Convert)
    {
        /// <summary><paramref name="bytes"/> in upper-case hex.</summary>
        public static string ToHexString(byte[] bytes) => Hex(bytes, "X2");

        /// <summary><paramref name="bytes"/> in lower-case hex.</summary>
        public static string ToHexStringLower(ReadOnlySpan<byte> bytes) => Hex(bytes.ToArray(), "x2");

        /// <summary><paramref name="bytes"/> in lower-case hex.</summary>
        public static string ToHexStringLower(byte[] bytes) => Hex(bytes, "x2");
    }

    extension(SHA256)
    {
        /// <summary><paramref name="bytes"/>' SHA-256.</summary>
        public static byte[] HashData(byte[] bytes)
        {
            using var hash = SHA256.Create();
            return hash.ComputeHash(bytes);
        }
    }

    extension(RandomNumberGenerator)
    {
        /// <summary><paramref name="length"/> random hex digits.</summary>
        public static string GetHexString(int length, bool lowercase)
        {
            var bytes = new byte[(length + 1) / 2];
            using (var generator = RandomNumberGenerator.Create())
            {
                generator.GetBytes(bytes);
            }
            return Hex(bytes, lowercase ? "x2" : "X2")[..length];
        }
    }

    extension(Stopwatch)
    {
        /// <summary>The time since <paramref name="started"/>, a <see cref="Stopwatch.GetTimestamp"/>.</summary>
        public static TimeSpan GetElapsedTime(long started) =>
            TimeSpan.FromTicks((long)((Stopwatch.GetTimestamp() - started) * ((double)TimeSpan.TicksPerSecond / Stopwatch.Frequency)));
    }

    extension(Process process)
    {
        /// <summary>Stops the process; .NET Standard can't reach the ones it started.</summary>
        public void Kill(bool entireProcessTree)
        {
            _ = entireProcessTree;
            process.Kill();
        }

        /// <summary>Waits <paramref name="timeout"/> for it to end: whether it did.</summary>
        public bool WaitForExit(TimeSpan timeout) => process.WaitForExit((int)Math.Min(int.MaxValue, timeout.TotalMilliseconds));
    }

    extension(TimeSpan span)
    {
        /// <summary>The span in microseconds, with a fraction.</summary>
        public double TotalMicroseconds => (double)span.Ticks / 10;
    }

    extension(DateTime moment)
    {
        /// <summary>The microseconds of its millisecond.</summary>
        public int Microsecond => (int)(moment.Ticks / 10 % 1000);
    }

    extension(Guid)
    {
        /// <summary>The UUID of 128 1 bits.</summary>
        public static Guid AllBitsSet => new(uint.MaxValue, ushort.MaxValue, ushort.MaxValue, 255, 255, 255, 255, 255, 255, 255, 255);
    }

    extension(decimal number)
    {
        /// <summary>Its digits after the point, as it holds them.</summary>
        public byte Scale => (byte)((decimal.GetBits(number)[3] >> 16) & 0xFF);
    }

    extension(decimal)
    {
        /// <summary>Writes its four 32-bit parts to <paramref name="bits"/>.</summary>
        public static int GetBits(decimal value, Span<int> bits)
        {
            decimal.GetBits(value).AsSpan().CopyTo(bits);
            return 4;
        }
    }

    extension(BigInteger)
    {
        /// <summary><paramref name="value"/> held to <paramref name="min"/> to <paramref name="max"/>.</summary>
        public static BigInteger Clamp(BigInteger value, BigInteger min, BigInteger max) => BigInteger.Min(BigInteger.Max(value, min), max);
    }

    extension(Math)
    {
        /// <summary>The 128-bit product, its high half returned and its low in <paramref name="low"/>.</summary>
        public static ulong BigMul(ulong left, ulong right, out ulong low)
        {
            var product = (BigInteger)left * right;
            low = (ulong)(product & ulong.MaxValue);
            return (ulong)(product >> 64);
        }

        /// <summary>The next double up, as .NET's is.</summary>
        public static double BitIncrement(double value)
        {
            var bits = BitConverter.DoubleToInt64Bits(value);
            if (((bits >> 32) & 0x7FF00000) >= 0x7FF00000)
            {
                return bits == unchecked((long)0xFFF0000000000000) ? double.MinValue : value;
            }
            if (bits == unchecked((long)0x8000000000000000))
            {
                return double.Epsilon;
            }
            return BitConverter.Int64BitsToDouble(bits + (bits < 0 ? -1 : 1));
        }

        /// <summary>The next double down, as .NET's is.</summary>
        public static double BitDecrement(double value)
        {
            var bits = BitConverter.DoubleToInt64Bits(value);
            if (((bits >> 32) & 0x7FF00000) >= 0x7FF00000)
            {
                return bits == 0x7FF0000000000000 ? double.MaxValue : value;
            }
            if (bits == 0)
            {
                return -double.Epsilon;
            }
            return BitConverter.Int64BitsToDouble(bits + (bits < 0 ? 1 : -1));
        }

        /// <summary><paramref name="value"/> × 2^<paramref name="power"/>, for a power a double's exponent holds.</summary>
        public static double ScaleB(double value, int power) =>
            power is >= -1022 and <= 1023 ? value * BitConverter.Int64BitsToDouble((long)(power + 1023) << 52) : value * Math.Pow(2, power);
    }

    extension(MathF)
    {
        /// <summary>The next float up, as .NET's is.</summary>
        public static float BitIncrement(float value)
        {
            var bits = BitConverter.SingleToInt32Bits(value);
            if ((bits & 0x7F800000) == 0x7F800000)
            {
                return bits == unchecked((int)0xFF800000) ? float.MinValue : value;
            }
            if (bits == unchecked((int)0x80000000))
            {
                return float.Epsilon;
            }
            return BitConverter.Int32BitsToSingle(bits + (bits < 0 ? -1 : 1));
        }

        /// <summary>The next float down, as .NET's is.</summary>
        public static float BitDecrement(float value)
        {
            var bits = BitConverter.SingleToInt32Bits(value);
            if ((bits & 0x7F800000) == 0x7F800000)
            {
                return bits == 0x7F800000 ? float.MaxValue : value;
            }
            if (bits == 0)
            {
                return -float.Epsilon;
            }
            return BitConverter.Int32BitsToSingle(bits + (bits < 0 ? 1 : -1));
        }

        /// <summary><paramref name="value"/> × 2^<paramref name="power"/>, for a power a float's exponent holds.</summary>
        public static float ScaleB(float value, int power) =>
            power is >= -126 and <= 127 ? value * BitConverter.Int32BitsToSingle((power + 127) << 23) : (float)(value * Math.Pow(2, power));
    }

    extension(ReadOnlySpan<byte> bytes)
    {
        /// <summary>The first place not holding <paramref name="value"/>, or -1.</summary>
        public int IndexOfAnyExcept(byte value)
        {
            for (var at = 0; at < bytes.Length; at++)
            {
                if (bytes[at] != value)
                {
                    return at;
                }
            }
            return -1;
        }
    }

    extension(Span<byte> bytes)
    {
        /// <summary>The first place not holding <paramref name="value"/>, or -1.</summary>
        public int IndexOfAnyExcept(byte value) => ((ReadOnlySpan<byte>)bytes).IndexOfAnyExcept(value);
    }

    /// <summary>The key and value.</summary>
    public static void Deconstruct<TKey, TValue>(this KeyValuePair<TKey, TValue> pair, out TKey key, out TValue value) =>
        (key, value) = (pair.Key, pair.Value);

    private static string Hex(byte[] bytes, string format) => string.Concat(bytes.Select(one => one.ToString(format, System.Globalization.CultureInfo.InvariantCulture)));
}

/// <summary>.NET 6 to 8's LINQ, for .NET Standard 2.1: each as .NET's orders and picks.</summary>
internal static class Enumerables
{
    /// <summary>The items in order, by the default comparer; stable.</summary>
    public static IOrderedEnumerable<T> Order<T>(this IEnumerable<T> items) => items.OrderBy(item => item);

    /// <summary>The items in the order <paramref name="comparer"/> says; stable.</summary>
    public static IOrderedEnumerable<T> Order<T>(this IEnumerable<T> items, IComparer<T>? comparer) => items.OrderBy(item => item, comparer);

    /// <summary>The first item with the least key, or the default where there's none.</summary>
    public static T? MinBy<T, TKey>(this IEnumerable<T> items, Func<T, TKey> key)
    {
        var comparer = Comparer<TKey>.Default;
        using var each = items.GetEnumerator();
        if (!each.MoveNext())
        {
            return default;
        }
        var (least, leastKey) = (each.Current, key(each.Current));
        while (each.MoveNext())
        {
            var itsKey = key(each.Current);
            if (comparer.Compare(itsKey, leastKey) < 0)
            {
                (least, leastKey) = (each.Current, itsKey);
            }
        }
        return least;
    }

    /// <summary>The first item <paramref name="test"/> holds for, or <paramref name="otherwise"/>.</summary>
    public static T FirstOrDefault<T>(this IEnumerable<T> items, Func<T, bool> test, T otherwise)
    {
        foreach (var item in items)
        {
            if (test(item))
            {
                return item;
            }
        }
        return otherwise;
    }

    /// <summary>Each item of the first beside the second's at its place, as far as the shorter goes.</summary>
    public static IEnumerable<(TFirst First, TSecond Second)> Zip<TFirst, TSecond>(this IEnumerable<TFirst> first, IEnumerable<TSecond> second) =>
        first.Zip(second, (one, other) => (one, other));

    /// <summary>The items in groups of <paramref name="size"/>, the last maybe fewer.</summary>
    public static IEnumerable<T[]> Chunk<T>(this IEnumerable<T> items, int size)
    {
        var group = new List<T>(size);
        foreach (var item in items)
        {
            group.Add(item);
            if (group.Count == size)
            {
                yield return [.. group];
                group.Clear();
            }
        }
        if (group.Count > 0)
        {
            yield return [.. group];
        }
    }

    /// <summary>A dictionary of the pairs.</summary>
    public static Dictionary<TKey, TValue> ToDictionary<TKey, TValue>(this IEnumerable<KeyValuePair<TKey, TValue>> pairs)
        where TKey : notnull => pairs.ToDictionary(pair => pair.Key, pair => pair.Value);
}
