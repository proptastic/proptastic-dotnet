namespace Proptastic;

/// <summary>
/// Values held as objects, a draw's values or a step's state, back as the type each was made as:
/// what a domain of <c>T</c> drew is a <c>T</c>.
/// </summary>
internal static class Untyped
{
    /// <summary>The value at <paramref name="place"/>, as the type its draw's domain draws.</summary>
    internal static T At<T>(this object?[] values, int place) => As<T>(values[place]);

    /// <summary><paramref name="value"/>, made as a <typeparamref name="T"/>, as one.</summary>
    // It was made as a T, so it's null only where T holds null, as string? does; the cast can't
    // tell a T that holds null from one that doesn't, so says any T may not. The one place a held
    // value is cast back, so the reason is said once.
    internal static T As<T>(object? value) => (T)value!;
}
