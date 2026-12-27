using System;
using System.Collections.Generic;

namespace Proptastic;

/// <summary>
/// A domain whose values a pin line writes as a form of your own: made by <c>WrittenAs(…)</c>. It
/// draws exactly as its domain does, so no seed, corpus entry or fingerprint changes.
/// </summary>
internal sealed class WrittenAs<T>(Domain<T> domain, Func<T, string> form) : Domain<T>
{
    internal override string? Refusal => domain.Refusal;

    internal override int Cases => domain.Cases;

    internal override string? Name => domain.Name;

    internal override string Shape => domain.Shape;

    internal override IReadOnlyList<ulong>? PlainChoices(T value) => domain.PlainChoices(value);

    /// <summary>The domain's value, noted with its form while a pin line is written.</summary>
    public override T Draw(Source source)
    {
        var value = domain.Draw(source);
        source.Note(value, form);
        return value;
    }
}
