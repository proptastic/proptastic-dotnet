using System;
using Proptastic.Report;

namespace Proptastic;

/// <summary>
/// What <see cref="Doubles{T}"/> asks of its type, <c>double</c> or <c>float</c>: each type's own
/// arithmetic, picked once for <typeparamref name="T"/> by its type, with no generic math and no
/// reflection, so .NET 10, .NET Standard 2.1 and IL2CPP draw the same numbers by the same code.
/// </summary>
/// <typeparam name="T"><c>double</c> or <c>float</c>.</typeparam>
internal abstract class FloatingNumbers<T>
{
    /// <summary>The types <c>Doubles</c> draws, as a refusal names them.</summary>
    internal const string Accepted = "double and float";

    /// <summary><typeparamref name="T"/>'s, or null where it's neither a double nor a float.</summary>
    internal static readonly FloatingNumbers<T>? Of =
        typeof(T) == typeof(double) ? (FloatingNumbers<T>)(object)new DoubleNumbers()
        : typeof(T) == typeof(float) ? (FloatingNumbers<T>)(object)new FloatNumbers()
        : null;

    /// <summary>The most.</summary>
    internal abstract T MaxValue { get; }

    /// <summary>The finite edges, each the nearest of its type.</summary>
    internal abstract T[] Edges { get; }

    /// <summary>NaN, the infinities, -0.0 and the smallest subnormal, in that order.</summary>
    internal abstract T[] Specials { get; }

    /// <summary>The negation.</summary>
    internal abstract T Negated(T value);

    /// <summary>The nearest <typeparamref name="T"/> to <paramref name="value"/>.</summary>
    internal abstract T FromDouble(double value);

    /// <summary>The value as a double, exactly.</summary>
    internal abstract double ToDouble(T value);

    /// <summary>The next number up.</summary>
    internal abstract T BitIncrement(T value);

    /// <summary>The next number down.</summary>
    internal abstract T BitDecrement(T value);

    /// <summary>2^<paramref name="power"/>.</summary>
    internal abstract T PowerOfTwo(int power);

    /// <summary>The sum, in the type's own arithmetic.</summary>
    internal abstract T Add(T left, T right);

    /// <summary>The difference, in the type's own arithmetic.</summary>
    internal abstract T Subtract(T left, T right);

    /// <summary>Whether <paramref name="left"/> is less, as <c>&lt;</c> is.</summary>
    internal abstract bool Less(T left, T right);

    /// <summary>Whether they're equal, as <c>==</c> is: NaN to nothing, -0.0 to 0.0.</summary>
    internal abstract bool Same(T left, T right);

    /// <summary>Whether its sign bit is set.</summary>
    internal abstract bool IsNegative(T value);

    /// <summary>Whether it's NaN.</summary>
    internal abstract bool IsNaN(T value);

    /// <summary>Whether it's neither NaN nor infinite.</summary>
    internal abstract bool IsFinite(T value);

    /// <summary>The number as C# writes it.</summary>
    internal abstract string Written(T value);

    private sealed class DoubleNumbers : FloatingNumbers<double>
    {
        private static readonly double[] DoubleEdges =
        [
            0.1, -0.1, 0.2, -0.2, 0.3, -0.3, 1.15, -1.15, 0.29, -0.29, 4.35, -4.35, 0.5, -0.5, 1.5, 2.5, -2.5,
            0.49999999999999994, 9_007_199_254_740_992.0, 9_007_199_254_740_994.0, 2.2250738585072014E-308, 1.0e7, 0.001,
        ];

        internal override double MaxValue => double.MaxValue;

        internal override double[] Edges => DoubleEdges;

        internal override double[] Specials => [double.NaN, double.PositiveInfinity, double.NegativeInfinity, -0.0, double.Epsilon];

        internal override double Negated(double value) => -value;

        internal override double FromDouble(double value) => value;

        internal override double ToDouble(double value) => value;

        internal override double BitIncrement(double value) => Math.BitIncrement(value);

        internal override double BitDecrement(double value) => Math.BitDecrement(value);

        internal override double PowerOfTwo(int power) => Math.ScaleB(1.0, power);

        internal override double Add(double left, double right) => left + right;

        internal override double Subtract(double left, double right) => left - right;

        internal override bool Less(double left, double right) => left < right;

        internal override bool Same(double left, double right) => left == right;

        internal override bool IsNegative(double value) => BitConverter.DoubleToInt64Bits(value) < 0;

        internal override bool IsNaN(double value) => double.IsNaN(value);

        internal override bool IsFinite(double value) => double.IsFinite(value);

        internal override string Written(double value) => Floating.Written(value);
    }

    private sealed class FloatNumbers : FloatingNumbers<float>
    {
        private static readonly float[] FloatEdges =
        [
            0.1f, -0.1f, 0.2f, -0.2f, 0.3f, -0.3f, 1.15f, -1.15f, 0.29f, -0.29f, 4.35f, -4.35f, 0.5f, -0.5f, 1.5f, 2.5f, -2.5f,
            0.49999997f, 16_777_216f, 16_777_218f, 1.17549435E-38f, 1.0e7f, 0.001f,
        ];

        internal override float MaxValue => float.MaxValue;

        internal override float[] Edges => FloatEdges;

        internal override float[] Specials => [float.NaN, float.PositiveInfinity, float.NegativeInfinity, -0.0f, float.Epsilon];

        internal override float Negated(float value) => -value;

        internal override float FromDouble(double value) => (float)value;

        internal override double ToDouble(float value) => value;

        internal override float BitIncrement(float value) => MathF.BitIncrement(value);

        internal override float BitDecrement(float value) => MathF.BitDecrement(value);

        internal override float PowerOfTwo(int power) => MathF.ScaleB(1.0f, power);

        internal override float Add(float left, float right) => left + right;

        internal override float Subtract(float left, float right) => left - right;

        internal override bool Less(float left, float right) => left < right;

        internal override bool Same(float left, float right) => left == right;

        internal override bool IsNegative(float value) => BitConverter.SingleToInt32Bits(value) < 0;

        internal override bool IsNaN(float value) => float.IsNaN(value);

        internal override bool IsFinite(float value) => float.IsFinite(value);

        internal override string Written(float value) => Floating.Written(value);
    }
}
