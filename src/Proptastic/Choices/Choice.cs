namespace Proptastic.Choices;

/// <summary>
/// One choice: its value, and the largest value it could take. Every value a domain draws is made
/// of choices, and the same choices draw the same value in every edition.
/// </summary>
internal readonly record struct Choice(ulong Value, ulong Bound);
