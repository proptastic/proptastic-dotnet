using System;
using System.Collections.Generic;

namespace Proptastic;

/// <summary>
/// Equality's laws over three values (decision 151), by <c>EqualityComparer&lt;T&gt;.Default</c>,
/// as a <c>HashSet</c> and a <c>Dictionary</c> compare: <c>reflexive</c>, <c>symmetric</c>,
/// <c>transitive</c>, <c>hash</c>, equal values hashing the same, and <c>null</c>,
/// <c>a.Equals(null)</c> false without throwing. Each fails the property.
/// </summary>
internal static class EqualityLaws
{
    /// <summary>The laws over a try's three values, <c>a</c>, <c>b</c> and <c>c</c>.</summary>
    internal static void Check<T>(T a, T b, T c)
    {
        var equal = EqualityComparer<T>.Default;
        if (!equal.Equals(a, a))
        {
            throw new BrokenLaw("reflexive", "a.Equals(a) is false");
        }
        T[] values = [a, b, c];
        Symmetric(values, equal);
        if (equal.Equals(a, b) && equal.Equals(b, c) && !equal.Equals(a, c))
        {
            throw new BrokenLaw("transitive", "a.Equals(b) and b.Equals(c), but a.Equals(c) is false");
        }
        Hash(values, equal);
        NotNull(a);
    }

    /// <summary>Each pair equal one way is equal the other.</summary>
    private static void Symmetric<T>(T[] values, EqualityComparer<T> equal)
    {
        foreach (var (one, other) in BrokenLaw.Pairs)
        {
            var (there, back) = (equal.Equals(values[one], values[other]), equal.Equals(values[other], values[one]));
            if (there != back)
            {
                var (first, second) = (BrokenLaw.Names[one], BrokenLaw.Names[other]);
                throw new BrokenLaw("symmetric", $"{first}.Equals({second}) is {Said(there)}, but {second}.Equals({first}) is {Said(back)}");
            }
        }
    }

    /// <summary>Each pair that's equal hashes the same.</summary>
    private static void Hash<T>(T[] values, EqualityComparer<T> equal)
    {
        foreach (var (one, other) in BrokenLaw.Pairs)
        {
            if (!equal.Equals(values[one], values[other]))
            {
                continue;
            }
            var (there, back) = (Hashed(values[one], equal), Hashed(values[other], equal));
            if (there != back)
            {
                var (first, second) = (BrokenLaw.Names[one], BrokenLaw.Names[other]);
                throw new BrokenLaw("hash", $"{first}.Equals({second}), but {first}.GetHashCode() is {there} and {second}.GetHashCode() is {back}");
            }
        }
    }

    private static int Hashed<T>(T value, EqualityComparer<T> equal) => value is null ? 0 : equal.GetHashCode(value);

    /// <summary><c>a.Equals(null)</c> is false, and doesn't throw.</summary>
    // Exactly what's checked: a value that says it equals null, or throws when asked.
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031", Justification = "Any exception Equals(null) throws breaks the law")]
    private static void NotNull<T>(T a)
    {
        if (a is null)
        {
            return;
        }
        bool equal;
        try
        {
            equal = a.Equals(null);
        }
        catch (Exception thrown)
        {
            throw new BrokenLaw("null", $"a.Equals(null) threw {thrown.GetType()}: {thrown.Message}", thrown);
        }
        if (equal)
        {
            throw new BrokenLaw("null", "a.Equals(null) is true");
        }
    }

    private static string Said(bool value) => value ? "true" : "false";
}
