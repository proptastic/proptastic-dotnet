using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Proptastic.Choices;

namespace Proptastic.Files;

/// <summary>
/// A replay token, a counterexample in one word: <c>pt1_50f2b393_1_0_1_1_0_1_0_1_0_1_z3</c>
/// (decision 226). <c>pt1</c> is its form, then the check, the 8 hex digits of a new
/// counterexample's id, then each choice's value without its bound, a run of zeros written once,
/// <c>z3</c>, and the tz database's version where the input drew a region zone, <c>tz2026e</c>.
/// It's all lower-case letters, digits and <c>_</c>, so no shell needs it quoted and a double
/// click selects it whole.
/// <para>
/// A replay draws each choice under the test's own domains, which give back the bounds, so the
/// check, made of the choices with their bounds, says whether they're the domains the token was
/// found under (<see cref="Fits"/>).
/// </para>
/// </summary>
internal sealed class Token
{
    /// <summary>The longest token a failure's <c>replay:</c> line shows unless asked; an event has any.</summary>
    internal const int ShownAtMost = 1_000;

    /// <summary>The most choices a token holds: past any try's, and a short word can't ask for more memory.</summary>
    internal const int ChoicesAtMost = 1_000_000;

    private const string Form = "pt1_";

    /// <summary>The most characters of a tz database's version a token holds.</summary>
    private const int VersionAtMost = 20;

    /// <summary>How many hex digits the check is.</summary>
    private const int CheckDigits = 8;

    private readonly string check;
    private readonly List<ulong> values = [];

    private Token(string check) => this.check = check;

    /// <summary>The tz database's version the input was found under, where it drew a region zone.</summary>
    internal string? Tzdb { get; private set; }

    /// <summary>The choices to replay, each with no bound: the domains that draw them give it.</summary>
    internal IReadOnlyList<Choice> Choices => [.. values.Select(value => new Choice(value, ulong.MaxValue))];

    /// <summary>The token as an error names it, however long: its form and check, <c>pt1_50f2b393_…</c>.</summary>
    internal string Shown => Form + check + (values.Count == 0 ? "" : "_…");

    /// <summary>
    /// The token for <paramref name="property"/>'s input <paramref name="choices"/>, drawn under
    /// the tz database <paramref name="tzdb"/> where it drew a region zone, left out where it isn't
    /// a version a token can hold; null for more choices than a token holds.
    /// </summary>
    internal static Token? Of(string property, IReadOnlyList<Choice> choices, string? tzdb)
    {
        if (choices.Count > ChoicesAtMost)
        {
            return null;
        }
        var token = new Token(Check(property, choices)) { Tzdb = tzdb is not null && IsVersion(tzdb) ? tzdb : null };
        token.values.AddRange(choices.Select(choice => choice.Value));
        return token;
    }

    /// <summary>Whether <paramref name="said"/> means to be a token, of this form or a later one, whole or not: <c>pt</c>, digits and <c>_</c>.</summary>
    internal static bool LooksLike(string said)
    {
        var end = said.IndexOf('_', StringComparison.Ordinal);
        return end > 2 && said.StartsWith("pt", StringComparison.Ordinal) && said[2..end].All(char.IsAsciiDigit);
    }

    /// <summary>Reads a token exactly as <see cref="ToString"/> writes it; null for anything else.</summary>
    internal static Token? Parse(string said)
    {
        if (!said.StartsWith(Form, StringComparison.Ordinal))
        {
            return null;
        }
        var words = said[Form.Length..].Split('_');
        var token = new Token(words[0]);
        var read = IsCheck(words[0]) && words.Skip(1).All(token.Took);
        // one way to write each: no leading zero, every run of zeros as one, and the version last
        return read && token.ToString() == said ? token : null;
    }

    /// <summary>
    /// Whether <paramref name="property"/> drew this token's input: <paramref name="drawn"/> starts
    /// with its choices, which with their bounds make its check. A stateful run may draw past them,
    /// where the run that failed stopped.
    /// </summary>
    internal bool Fits(string property, IReadOnlyList<Choice> drawn) =>
        Check(property, drawn.Take(values.Count)) == check;

    /// <summary>Whether it holds as many choices as <paramref name="drawn"/>, and they fit <paramref name="property"/>.</summary>
    internal bool Is(string property, IReadOnlyList<Choice> drawn) => drawn.Count == values.Count && Fits(property, drawn);

    /// <summary>The token whole: <c>pt1_50f2b393_1_0_1_z3</c>.</summary>
    public override string ToString()
    {
        var text = new StringBuilder(Form).Append(check);
        var at = 0;
        while (at < values.Count)
        {
            var zeros = values.Skip(at).TakeWhile(value => value == 0).Count();
            text.Append(zeros > 1 ? "_z" + zeros.ToString(CultureInfo.InvariantCulture) : "_" + values[at].ToString(CultureInfo.InvariantCulture));
            at += Math.Max(1, zeros);
        }
        return Tzdb is null ? text.ToString() : text.Append("_tz").Append(Tzdb).ToString();
    }

    /// <summary>Takes in <paramref name="word"/>, a choice <c>7</c>, zeros <c>z3</c> or a version <c>tz2026e</c>; false where it's none of them, or there are more choices than a token holds.</summary>
    private bool Took(string word)
    {
        if (word.StartsWith("tz", StringComparison.Ordinal))
        {
            Tzdb = word[2..];
            return IsVersion(Tzdb);
        }
        var zeros = word.StartsWith('z');
        if (ChoiceSequence.Number(zeros ? word[1..] : word) is not { } number)
        {
            return false;
        }
        var more = zeros ? number : 1;
        if (more > (ulong)(ChoicesAtMost - values.Count))
        {
            return false;
        }
        values.AddRange(Enumerable.Repeat(zeros ? 0 : number, (int)more));
        return true;
    }

    /// <summary>The check: the hex digits of the id a counterexample of <paramref name="property"/> with <paramref name="choices"/> is given when it's first saved.</summary>
    private static string Check(string property, IEnumerable<Choice> choices) =>
        Counterexamples.Id(property, new ChoiceSequence(choices).Text)[1..];

    private static bool IsCheck(string word) => word.Length == CheckDigits && word.All(digit => digit is (>= '0' and <= '9') or (>= 'a' and <= 'f'));

    private static bool IsVersion(string said) =>
        said.Length is > 0 and <= VersionAtMost && said.All(letter => letter is (>= '0' and <= '9') or (>= 'a' and <= 'z'));
}
