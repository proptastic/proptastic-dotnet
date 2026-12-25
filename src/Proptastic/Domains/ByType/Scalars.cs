using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text;

namespace Proptastic;

/// <summary>
/// The domain <c>Any&lt;T&gt;()</c> draws each scalar type from (decision 84): every integer width
/// and <see cref="BigInteger"/>, <see cref="float"/> and <see cref="double"/>, <see cref="bool"/>, <see cref="string"/>,
/// <see cref="Rune"/> and <see cref="char"/>, <see cref="decimal"/>, <see cref="Guid"/>, and the
/// date and time types, each from its own word, so a record's property draws what the word would.
/// A <see cref="TimeSpan"/> is a length of time, as <c>Durations()</c> draws one: an offset from
/// UTC is a <see cref="TimeSpan"/> too, so <c>Offsets()</c> is given with <c>With</c>.
/// </summary>
internal static class Scalars
{
    /// <summary>A <see cref="Rune"/>: one character as strings draw it, in strings' order, <c>a</c> the simplest (E26).</summary>
    private static readonly Domain<Rune> Runes = new Made<Rune>(source => new Rune(CodePoints.All.Scalar(source)));

    /// <summary>A <see cref="char"/>: a character of the Basic Multilingual Plane in strings' order, never a lone surrogate (E26).</summary>
    private static readonly Domain<char> Units = new Made<char>(CodePoints.All.Unit);

    private static readonly Dictionary<Type, Func<Domain<object?>>> ByType = new()
    {
        [typeof(int)] = () => Boxed(Properties.Integers()),
        [typeof(long)] = () => Boxed(Properties.Integers<long>()),
        [typeof(short)] = () => Boxed(Properties.Integers<short>()),
        [typeof(sbyte)] = () => Boxed(Properties.Integers<sbyte>()),
#if NET
        [typeof(Int128)] = () => Boxed(Properties.Integers<Int128>()),
#endif
        [typeof(byte)] = () => Boxed(Properties.Integers<byte>()),
        [typeof(ushort)] = () => Boxed(Properties.Integers<ushort>()),
        [typeof(uint)] = () => Boxed(Properties.Integers<uint>()),
        [typeof(ulong)] = () => Boxed(Properties.Integers<ulong>()),
#if NET
        [typeof(UInt128)] = () => Boxed(Properties.Integers<UInt128>()),
#endif
        [typeof(BigInteger)] = () => Boxed(Properties.BigIntegers()),
        [typeof(nint)] = () => Boxed(Properties.Integers<nint>()),
        [typeof(nuint)] = () => Boxed(Properties.Integers<nuint>()),
        [typeof(double)] = () => Boxed(Properties.Doubles()),
        [typeof(float)] = () => Boxed(Properties.Floats()),
        [typeof(bool)] = () => Boxed(Properties.Booleans()),
        [typeof(string)] = () => Boxed(Properties.Strings()),
#if NET
        [typeof(Rune)] = () => Boxed(Runes),
#endif
        [typeof(char)] = () => Boxed(Units),
        [typeof(decimal)] = () => Boxed(Properties.Decimals()),
        [typeof(Guid)] = () => Boxed(Properties.Uuids()),
#if NET
        // on .NET Standard 2.1, which has neither type, Dates() and Times() draw DateTimes and
        // TimeSpans, and Any<DateTime>() and Any<TimeSpan>() stay DateTimes() and Durations()
        [typeof(DateOnly)] = () => Boxed(Properties.Dates()),
        [typeof(TimeOnly)] = () => Boxed(Properties.Times()),
#endif
        [typeof(DateTime)] = () => Boxed(Properties.DateTimes()),
        [typeof(DateTimeOffset)] = () => Boxed(Properties.Instants()),
        [typeof(TimeSpan)] = () => Boxed(Properties.Durations()),
    };

    /// <summary>The domain of <paramref name="type"/>, a scalar; null for any other type.</summary>
    internal static Domain<object?>? Of(Type type) => ByType.TryGetValue(type, out var made) ? made() : null;

    /// <summary><paramref name="domain"/>'s values as objects, its shape and refusal kept.</summary>
    internal static Domain<object?> Boxed<T>(Domain<T> domain) => new BoxedDomain<T>(domain);

    private sealed class BoxedDomain<T>(Domain<T> domain) : Domain<object?>
    {
        internal override string? Refusal => domain.Refusal;

        internal override string Shape => domain.Shape;

        internal override IReadOnlyList<ulong>? PlainChoices(object? value) => value is T typed ? domain.PlainChoices(typed) : null;

        public override object? Draw(Source source) => source.Draw(domain);
    }
}
