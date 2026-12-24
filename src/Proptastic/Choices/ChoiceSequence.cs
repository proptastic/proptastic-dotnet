using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;

namespace Proptastic.Choices;

/// <summary>
/// A choice sequence as the library's files write it: each choice its value and the bound it was
/// drawn under, unsigned, one space apart, <c>1/1 124/255 0/1</c>. A counterexample file's and a
/// corpus entry's <c>choices=</c> line hold one; replaying it gives the same input. The text is
/// the contract's (<c>counterexamples.choices</c>), pinned as a grammar: ASCII digits only, no
/// sign, no leading zero, exactly one space between choices and none around them. A value alone,
/// <c>7</c>, is read as bound 2^64-1, any value, and written with it. Anything else is refused
/// rather than guessed at.
/// </summary>
internal sealed class ChoiceSequence : IEquatable<ChoiceSequence>
{
    /// <summary>
    /// The text as the file wrote it: what a counterexample's id and a corpus entry's name are
    /// worked from, never written again from the numbers.
    /// </summary>
    internal string Text { get; }

    internal ImmutableArray<Choice> Choices { get; }

    /// <summary>Choices a run drew: their text is the text a writer writes.</summary>
    internal ChoiceSequence(IEnumerable<Choice> choices)
    {
        Choices = [.. choices];
        Text = Written(Choices);
    }

    private ChoiceSequence(string text, ImmutableArray<Choice> choices)
    {
        Text = text;
        Choices = choices;
    }

    /// <summary>
    /// Reads <paramref name="text"/>, exactly as a <c>choices=</c> line holds it after the
    /// <c>=</c>; what breaks the grammar is said.
    /// </summary>
    /// <exception cref="ChoicesException">The text breaks the grammar.</exception>
    internal static ChoiceSequence Parse(string text)
    {
        var read = text.Length == 0
            ? []
            : text.Split(' ').Select(word => ReadChoice(word, text)).ToImmutableArray();
        return new ChoiceSequence(text, read);
    }

    /// <summary>The text a writer writes: each choice as its value, a slash and its bound.</summary>
    public override string ToString() => Written(Choices);

    public bool Equals(ChoiceSequence? other) =>
        other is not null && Text == other.Text && Choices.SequenceEqual(other.Choices);

    public override bool Equals(object? obj) => Equals(obj as ChoiceSequence);

    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Text);

    private static string Written(IEnumerable<Choice> choices) =>
        string.Join(' ', choices.Select(choice => $"{choice.Value}/{choice.Bound}"));

    private static Choice ReadChoice(string word, string text)
    {
        if (word.Length == 0)
        {
            throw new ChoicesException(
                $"`{text}` has a space too many: choices are one space apart, with none before"
                + " the first or after the last");
        }
        var parts = word.Split('/', 2);
        var value = Number(parts[0]);
        var bound = parts.Length == 1 ? ulong.MaxValue : Number(parts[1]);
        if (value is null || bound is null)
        {
            throw new ChoicesException(
                $"`{word}` isn't a choice, which is a value and its bound, as `124/255`");
        }
        return new Choice(value.Value, bound.Value);
    }

    /// <summary><c>0</c>, or ASCII digits without a leading zero, that fit in 64 bits.</summary>
    internal static ulong? Number(string digits)
    {
        var plain = digits.Length > 0 && digits.All(char.IsAsciiDigit)
            && (digits == "0" || digits[0] != '0');
        return plain && ulong.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            ? number
            : null;
    }
}

/// <summary>Choices' text that breaks the grammar, with what's wrong.</summary>
internal sealed class ChoicesException(string message) : Exception(message);
