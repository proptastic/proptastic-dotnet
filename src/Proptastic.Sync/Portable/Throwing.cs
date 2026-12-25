using System;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace Proptastic;

/// <summary>
/// .NET's argument checks, which .NET Standard 2.1 lacks, as static extensions of the exceptions:
/// the library calls <c>ArgumentNullException.ThrowIfNull(x)</c> on either. In namespace
/// <c>Proptastic</c>, which encloses all the library's code.
/// </summary>
internal static class Throwing
{
    extension(ArgumentNullException)
    {
        /// <summary>Throws if <paramref name="argument"/> is null.</summary>
        public static void ThrowIfNull([NotNull] object? argument, [CallerArgumentExpression(nameof(argument))] string? paramName = null)
        {
            if (argument is null)
            {
                throw new ArgumentNullException(paramName);
            }
        }
    }

    extension(ArgumentOutOfRangeException)
    {
        /// <summary>Throws if <paramref name="value"/> is less than <paramref name="other"/>.</summary>
        public static void ThrowIfLessThan<T>(T value, T other, [CallerArgumentExpression(nameof(value))] string? paramName = null)
            where T : IComparable<T>
        {
            if (value.CompareTo(other) < 0)
            {
                throw new ArgumentOutOfRangeException(paramName, value, $"{paramName} ('{value}') must be greater than or equal to '{other}'.");
            }
        }
    }
}
