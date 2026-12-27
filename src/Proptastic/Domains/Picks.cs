using System;
using System.Collections.Generic;
using System.Linq;

namespace Proptastic;

/// <summary><c>false</c> and <c>true</c>, each as likely, <c>false</c> the simpler: made by <c>Booleans()</c>.</summary>
internal sealed class Booleans : Domain<bool>
{
    internal override string Shape => "Booleans()";

    /// <summary><c>false</c> from a choice of 0, <c>true</c> from 1.</summary>
    public override bool Draw(Source source) => source.Flag(0.5);
}

/// <summary>One of the values given, each as likely, the first the simplest: made by <c>Elements(…)</c>.</summary>
internal sealed class Elements<T>(IReadOnlyList<T> values, string? refusal = null) : Domain<T>
{
    private const string NoValues = "proptastic: Elements(…) needs at least one value";

    internal override string? Refusal => refusal ?? (values.Count == 0 ? NoValues : null);

    internal override string Shape => $"Elements({values.Count})";

    /// <summary>The distinct cases among the values: an F# union's case, an enum's constant, or the value's type.</summary>
    internal override int Cases => Proptastic.Cases.Among(values);

    /// <summary>The values without every copy of <paramref name="excluded"/>, so the rest keep their order and none is drawn. Refused if none is left.</summary>
    private protected override Domain<T> Without(T[] excluded)
    {
        ArgumentNullException.ThrowIfNull(excluded);
        var left = values.Where(value => !excluded.Contains(value)).ToList();
        var emptied = values.Count > 0 && left.Count == 0 ? "proptastic: Elements(…).Excluding(…) leaves no value to draw" : null;
        return new Elements<T>(left, refusal ?? emptied);
    }

    /// <summary>The value at the index a choice picks, each index as likely at random.</summary>
    public override T Draw(Source source)
    {
        if (values.Count == 0)
        {
            source.Stop(refusal ?? NoValues);
            // refused: the try stops on the refusal, so the value drawn is never seen
            return default!;
        }
        return values[(int)source.Among(values.Count)];
    }
}

/// <summary>A domain weighing <c>Weight</c> in a <c>OneOf</c>: made by <c>Weighted(…)</c>.</summary>
internal sealed class Weighted<T>(int weight, Domain<T> domain) : Domain<T>
{
    internal ulong Weight => (ulong)Math.Max(weight, 1);

    internal override string? Refusal =>
        weight < 1 ? $"proptastic: Weighted(…) needs a weight of 1 or more, not {weight}" : domain.Refusal;

    internal override string Shape => $"Weighted({Weight},{domain.Shape})";

    internal override int Cases => domain.Cases;

    public override T Draw(Source source) => source.Draw(domain);
}

/// <summary>A value from one of several domains, each as likely unless weighted, the first the simplest: made by <c>OneOf(…)</c>.</summary>
internal sealed class OneOf<T>(IReadOnlyList<Domain<T>> parts) : Domain<T>
{
    private const string NoParts = "proptastic: OneOf(…) needs at least one domain";

    internal override string? Refusal =>
        parts.Count == 0 ? NoParts : parts.Select(part => part.Refusal).FirstOrDefault(refusal => refusal is not null);

    internal override string Shape => $"OneOf({string.Join(",", parts.Select(part => part.Shape))})";

    /// <summary>Each part's weight, in order.</summary>
    private readonly ulong[] weights = [.. parts.Select(WeightOf)];

    /// <summary>What its parts count, together.</summary>
    internal override int Cases => Math.Max(1, parts.Sum(part => part.Cases));

    /// <summary>A value from the part a pick up to the total weight falls in, by each part's weight.</summary>
    public override T Draw(Source source)
    {
        if (parts.Count == 0)
        {
            source.Stop(NoParts);
            // refused: the try stops on the refusal, so the value drawn is never seen
            return default!;
        }
        var variant = source.Open(Label.Variant);
        var pick = source.Among(weights);
        var at = 0;
        while (pick >= WeightOf(parts[at]))
        {
            pick -= WeightOf(parts[at]);
            at++;
        }
        var value = source.Draw(parts[at]);
        source.Close(variant);
        return value;
    }

    private static ulong WeightOf(Domain<T> part) => part is Weighted<T> weighted ? weighted.Weight : 1;
}
