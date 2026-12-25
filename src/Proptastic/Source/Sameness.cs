using System.Collections.Generic;
using System.Linq;
using Proptastic.Choices;

namespace Proptastic;

/// <summary>Checking a value's plain choices by a sameness of the domain's own, for values <c>Equals</c> can't tell apart by content.</summary>
public sealed partial class Source
{
    /// <summary>
    /// The choices <paramref name="domain"/> draws <paramref name="value"/> from, as
    /// <see cref="Checked{T}(Domain{T}, T, IReadOnlyList{ulong}?)"/> gives them, the value drawn
    /// told from <paramref name="value"/> by <paramref name="same"/>: a byte string by its bytes.
    /// </summary>
    internal Choice[]? CheckedBy<T>(Domain<T> domain, T value, IReadOnlyList<ulong>? from, IEqualityComparer<T> same)
    {
        if (from is null || checking)
        {
            return null;
        }
        var check = Replay([.. from.Select(choice => new Choice(choice, ulong.MaxValue))]);
        check.checking = true;
        return same.Equals(domain.Draw(check), value) ? [.. check.drawn] : null;
    }
}
