using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Proptastic.Sync.Portable;

/// <summary>.NET's <c>ReferenceEqualityComparer</c>, which .NET Standard 2.1 lacks: objects equal only as the same object.</summary>
internal sealed class ReferenceEqualityComparer : IEqualityComparer<object?>
{
    private ReferenceEqualityComparer()
    {
    }

    /// <summary>The one there is.</summary>
    public static ReferenceEqualityComparer Instance { get; } = new();

    /// <inheritdoc/>
    public new bool Equals(object? x, object? y) => ReferenceEquals(x, y);

    /// <inheritdoc/>
    public int GetHashCode(object? obj) => RuntimeHelpers.GetHashCode(obj!);
}
