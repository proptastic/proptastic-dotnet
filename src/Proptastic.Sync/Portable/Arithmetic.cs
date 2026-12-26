using System;

namespace Proptastic.Sync.Portable;

/// <summary>
/// A number's sum, difference and one, wrapping as C#'s <c>unchecked</c> does, for .NET Standard
/// 2.1, which has no generic math: picked once for <typeparamref name="T"/> by its type, with no
/// reflection, so IL2CPP compiles each ahead of time.
/// </summary>
/// <typeparam name="T">The number type.</typeparam>
internal static class Arithmetic<T>
    where T : struct
{
    private static readonly (Func<T, T, T> Add, Func<T, T, T> Subtract, T One) Operations = Of();

    /// <summary>One.</summary>
    public static T One => Operations.One;

    /// <summary><paramref name="left"/> plus <paramref name="right"/>, wrapping.</summary>
    public static T Add(T left, T right) => Operations.Add(left, right);

    /// <summary><paramref name="left"/> less <paramref name="right"/>, wrapping.</summary>
    public static T Subtract(T left, T right) => Operations.Subtract(left, right);

    private static (Func<T, T, T>, Func<T, T, T>, T) Of() => typeof(T) switch
    {
        _ when typeof(T) == typeof(sbyte) => Of<sbyte>((left, right) => unchecked((sbyte)(left + right)), (left, right) => unchecked((sbyte)(left - right)), (sbyte)1),
        _ when typeof(T) == typeof(byte) => Of<byte>((left, right) => unchecked((byte)(left + right)), (left, right) => unchecked((byte)(left - right)), (byte)1),
        _ when typeof(T) == typeof(short) => Of<short>((left, right) => unchecked((short)(left + right)), (left, right) => unchecked((short)(left - right)), (short)1),
        _ when typeof(T) == typeof(ushort) => Of<ushort>((left, right) => unchecked((ushort)(left + right)), (left, right) => unchecked((ushort)(left - right)), (ushort)1),
        _ when typeof(T) == typeof(int) => Of<int>((left, right) => unchecked((int)(left + right)), (left, right) => unchecked((int)(left - right)), (int)1),
        _ when typeof(T) == typeof(uint) => Of<uint>((left, right) => unchecked((uint)(left + right)), (left, right) => unchecked((uint)(left - right)), (uint)1),
        _ when typeof(T) == typeof(long) => Of<long>((left, right) => unchecked((long)(left + right)), (left, right) => unchecked((long)(left - right)), (long)1),
        _ when typeof(T) == typeof(ulong) => Of<ulong>((left, right) => unchecked((ulong)(left + right)), (left, right) => unchecked((ulong)(left - right)), (ulong)1),
        _ when typeof(T) == typeof(nint) => Of<nint>((left, right) => unchecked((nint)(left + right)), (left, right) => unchecked((nint)(left - right)), (nint)1),
        _ when typeof(T) == typeof(nuint) => Of<nuint>((left, right) => unchecked((nuint)(left + right)), (left, right) => unchecked((nuint)(left - right)), (nuint)1),
        _ when typeof(T) == typeof(char) => Of<char>((left, right) => unchecked((char)(left + right)), (left, right) => unchecked((char)(left - right)), (char)1),
        _ when typeof(T) == typeof(float) => Of<float>((left, right) => unchecked((float)(left + right)), (left, right) => unchecked((float)(left - right)), (float)1),
        _ when typeof(T) == typeof(double) => Of<double>((left, right) => unchecked((double)(left + right)), (left, right) => unchecked((double)(left - right)), (double)1),
        _ when typeof(T) == typeof(decimal) => Of<decimal>((left, right) => unchecked((decimal)(left + right)), (left, right) => unchecked((decimal)(left - right)), (decimal)1),
        _ => throw new NotSupportedException($"{typeof(T).Name} isn't a number Atomics adds"),
    };

    private static (Func<T, T, T>, Func<T, T, T>, T) Of<TNumber>(Func<TNumber, TNumber, TNumber> add, Func<TNumber, TNumber, TNumber> subtract, TNumber one)
        where TNumber : struct =>
        ((Func<T, T, T>)(object)add, (Func<T, T, T>)(object)subtract, (T)(object)one);
}
