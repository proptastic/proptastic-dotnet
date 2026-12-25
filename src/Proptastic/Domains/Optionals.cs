using System;

namespace Proptastic;

/// <summary>
/// No value first, then a value from <c>values</c>, three tries in four: made by <c>Optionals(…)</c>.
/// <paramref name="some"/> makes the optional of a value drawn, and <paramref name="none"/> is the
/// optional with none, so one class draws a <c>Nullable&lt;T&gt;</c> and a nullable reference alike.
/// </summary>
internal sealed class Optionals<T, TOptional>(Domain<T> values, Func<T, TOptional> some, TOptional none) : Domain<TOptional>
{
    /// <summary>How likely a value is, so most tries have one.</summary>
    private const double Some = 0.75;

    internal override string? Refusal => values.Refusal;

    internal override string Shape => $"Optionals({values.Shape})";

    /// <summary>A flag, then the value if the flag says there's one: a flag of 0 is the simplest, none.</summary>
    public override TOptional Draw(Source source)
    {
        var optional = source.Open(Label.Optional);
        var value = source.Flag(Some) ? some(source.Draw(values)) : none;
        source.Close(optional);
        return value;
    }
}
