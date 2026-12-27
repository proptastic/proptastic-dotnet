using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Proptastic.Report;

namespace Proptastic;

/// <summary>What a part of a regular expression draws: a character, a fixed text, a sequence, a choice or a repeat.</summary>
internal abstract record Node
{
    /// <summary>One character of a class.</summary>
    internal sealed record Chars(CharacterClass Class) : Node;

    /// <summary>Text drawn as it is: a literal past the Basic Multilingual Plane, two UTF-16 units.</summary>
    internal sealed record Fixed(string Text) : Node;

    /// <summary>Each part in turn.</summary>
    internal sealed record Sequence(IReadOnlyList<Node> Parts) : Node;

    /// <summary>One of the alternatives, the first the simplest.</summary>
    internal sealed record Either(IReadOnlyList<Node> Alternatives) : Node;

    /// <summary><paramref name="Node"/> at least <paramref name="Least"/> times, and at most <paramref name="Most"/>, or with no most.</summary>
    internal sealed record Repeat(Node Node, int Least, int? Most) : Node;

    internal static readonly Node Nothing = new Sequence([]);
}

/// <summary>
/// Reads a .NET regular expression into what it draws, for the parts that draw a character, and
/// refuses by name a part that limits a match without drawing one (decision 42).
/// </summary>
internal sealed class Pattern
{
    private readonly string pattern;
    private int at;

    private Pattern(string pattern) => this.pattern = pattern;

    /// <summary><paramref name="pattern"/> read, or refused with an <see cref="ArgumentException"/> naming the part it can't draw.</summary>
    internal static Node Parse(string pattern)
    {
        var reader = new Pattern(pattern);
        var node = reader.Alternation();
        return reader.at < pattern.Length ? throw new FormatException("an unbalanced parenthesis") : node;
    }

    private bool More => at < pattern.Length;

    private char Next => pattern[at];

    private Node Alternation()
    {
        List<Node> alternatives = [Concatenation()];
        while (More && Next == '|')
        {
            at++;
            alternatives.Add(Concatenation());
        }
        return alternatives.Count == 1 ? alternatives[0] : new Node.Either(alternatives);
    }

    private Node Concatenation()
    {
        var parts = new List<Node>();
        while (More && Next is not ('|' or ')'))
        {
            var atom = Atom();
            parts.Add(Quantified(atom));
        }
        return parts.Count == 1 ? parts[0] : new Node.Sequence(parts);
    }

    /// <summary><paramref name="atom"/> under its quantifier, if one follows, lazy or not; a quantifier on a quantifier refused.</summary>
    private Node Quantified(Node atom)
    {
        if (Quantifier() is not { } range)
        {
            return atom;
        }
        if (More && Next == '?')
        {
            at++;
        }
        var next = at;
        if (Quantifier() is not null)
        {
            throw Refused("a quantifier on a quantifier", next, at - next);
        }
        return new Node.Repeat(atom, range.Least, range.Most);
    }

    /// <summary>The quantifier at the reading place, read past, or null where there's none: a <c>{</c> that starts none is a literal.</summary>
    private (int Least, int? Most)? Quantifier()
    {
        if (!More)
        {
            return null;
        }
        switch (Next)
        {
            case '*':
                at++;
                return (0, null);
            case '+':
                at++;
                return (1, null);
            case '?':
                at++;
                return (0, 1);
            case '{' when Braced() is { } braced:
                return braced;
            default:
                return null;
        }
    }

    /// <summary><c>{n}</c>, <c>{n,}</c> or <c>{n,m}</c> at the reading place, read past; null where the brace starts none.</summary>
    private (int Least, int? Most)? Braced()
    {
        var close = pattern.IndexOf('}', at);
        if (close < 0)
        {
            return null;
        }
        var inside = pattern[(at + 1)..close].Split(',');
        if (inside.Length > 2 || !int.TryParse(inside[0], NumberStyles.None, CultureInfo.InvariantCulture, out var least))
        {
            return null;
        }
        int? most = least;
        if (inside.Length == 2 && !TryMost(inside[1], out most))
        {
            return null;
        }
        at = close + 1;
        return (least, most);
    }

    /// <summary>The most a <c>{n,m}</c> repeats, <paramref name="written"/> after its comma: none where it's empty; false where it's no number.</summary>
    private static bool TryMost(string written, out int? most)
    {
        most = null;
        if (written.Length == 0)
        {
            return true;
        }
        if (!int.TryParse(written, NumberStyles.None, CultureInfo.InvariantCulture, out var upper))
        {
            return false;
        }
        most = upper;
        return true;
    }

    private Node Atom()
    {
        var start = at;
        switch (Next)
        {
            case '(':
                return Group();
            case '[':
                return new Node.Chars(CharacterClass.Of(BracketText()));
            case '.':
                at++;
                return new Node.Chars(CharacterClass.Of("."));
            case '^':
                at++;
                return start == 0 ? Node.Nothing : throw Refused("an anchor inside the expression", start, 1);
            case '$':
                at++;
                return at == pattern.Length ? Node.Nothing : throw Refused("an anchor inside the expression", start, 1);
            case '\\':
                return Escape();
            default:
                return Literal();
        }
    }

    /// <summary>One character as it is, or a surrogate pair as the text it is.</summary>
    private Node Literal()
    {
        if (char.IsHighSurrogate(Next) && at + 1 < pattern.Length && char.IsLowSurrogate(pattern[at + 1]))
        {
            at += 2;
            return new Node.Fixed(pattern[(at - 2)..at]);
        }
        at++;
        return new Node.Chars(CharacterClass.Single(pattern[at - 1]));
    }

    /// <summary>A group: plain, non-capturing or named; anything else in parentheses that draws no character of its own is refused.</summary>
    private Node Group()
    {
        var start = at;
        at++;
        if (More && Next == '?')
        {
            GroupKind(start);
        }
        var inside = Alternation();
        if (!More || Next != ')')
        {
            throw new FormatException("an unbalanced parenthesis");
        }
        at++;
        return inside;
    }

    /// <summary>Reads past <c>?:</c>, <c>?&lt;name&gt;</c> or <c>?'name'</c>; refuses a lookaround, a flag, an atomic group, a conditional, a balancing group or a comment.</summary>
    private void GroupKind(int start)
    {
        var rest = pattern[at..];
        if (rest.StartsWith("?:", StringComparison.Ordinal))
        {
            at += 2;
            return;
        }
        foreach (var lookaround in (string[])["?<=", "?<!", "?=", "?!"])
        {
            if (rest.StartsWith(lookaround, StringComparison.Ordinal))
            {
                throw Refused("a lookaround", start, lookaround.Length + 1);
            }
        }
        if (rest.StartsWith("?<", StringComparison.Ordinal) || rest.StartsWith("?'", StringComparison.Ordinal))
        {
            Named(start, rest[1] == '<' ? '>' : '\'');
            return;
        }
        throw Unnamed(start, rest);
    }

    /// <summary>Reads past a named group's name, refusing a balancing group's.</summary>
    private void Named(int start, char closing)
    {
        var close = pattern.IndexOf(closing, at + 2);
        if (pattern[(at + 2)..close].Contains('-', StringComparison.Ordinal))
        {
            throw Refused("a balancing group", start, close - start + 1);
        }
        at = close + 1;
    }

    /// <summary>The refusal of a group that starts <c>(?</c> and is neither non-capturing, a lookaround nor named.</summary>
    private Refusal Unnamed(int start, string rest)
    {
        switch (rest[1])
        {
            case '>':
                return Refused("an atomic group", start, 3);
            case '(':
                return Refused("a conditional", start, 3);
            case '#':
                return Refused("a comment", start, pattern.IndexOf(')', at) - start + 1);
        }
        var flags = rest.Skip(1).TakeWhile(each => char.IsAsciiLetter(each) || each == '-').Count();
        var after = at + 1 + flags;
        return after < pattern.Length && pattern[after] == ':'
            ? Refused("a flag", at + 1, flags)
            : Refused("a flag", start, after - start + 1);
    }

    /// <summary>An escape: a shorthand class, a literal character, or a part that draws none, refused.</summary>
    private Node Escape()
    {
        var start = at;
        at += 2;
        var escaped = pattern[at - 1];
        switch (escaped)
        {
            case 'd' or 'D' or 'w' or 'W' or 's' or 'S':
                return new Node.Chars(CharacterClass.Of(pattern[start..at]));
            case 'A' or 'z' or 'Z' or 'G':
                return Anchor(start, escaped);
            case >= '1' and <= '9' when !RefersBack(start):
                at = start + 1 + pattern.Skip(start + 1).Take(3).TakeWhile(digit => digit is >= '0' and <= '7').Count();
                return new Node.Chars(CharacterClass.Of(pattern[start..at]));
            case 'b' or 'B' or 'p' or 'P' or 'k' or (>= '1' and <= '9'):
                throw Undrawn(start, escaped);
            default:
                at = EscapeEnd(start);
                return (Node?)Paired(start) ?? new Node.Chars(CharacterClass.Of(pattern[start..at]));
        }
    }

    /// <summary>A surrogate pair written as two <c>\u</c> escapes, read past, as the one character it is; null where the escape at <paramref name="start"/> starts none.</summary>
    private Node.Fixed? Paired(int start)
    {
        if (at - start != 6 || pattern[start + 1] != 'u' || at + 6 > pattern.Length || pattern[at..(at + 2)] != "\\u")
        {
            return null;
        }
        var high = (char)int.Parse(pattern[(start + 2)..at], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        if (!char.IsHighSurrogate(high) || !int.TryParse(pattern[(at + 2)..(at + 6)], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var low) || !char.IsLowSurrogate((char)low))
        {
            return null;
        }
        at += 6;
        return new Node.Fixed(string.Concat(high, (char)low));
    }

    /// <summary><c>\A</c> at the start or <c>\z</c>, <c>\Z</c> at the end, which draw nothing; any other refused.</summary>
    private Node Anchor(int start, char escaped) =>
        (escaped == 'A' && start == 0) || (escaped is 'z' or 'Z' && at == pattern.Length)
            ? Node.Nothing
            : throw Refused("an anchor inside the expression", start, 2);

    /// <summary>The refusal of an escape that draws no character: a boundary, a Unicode property or a back reference.</summary>
    private Refusal Undrawn(int start, char escaped)
    {
        switch (escaped)
        {
            case 'b' or 'B':
                return Refused("a boundary", start, 2);
            case 'p' or 'P':
                return Refused("a Unicode property", start, pattern.IndexOf('}', at) + 1 - start);
            case 'k':
                return Refused("a back reference", start, pattern.IndexOfAny(['>', '\''], at + 1) + 1 - start);
            default:
                var digits = pattern.Skip(at).TakeWhile(char.IsAsciiDigit).Count();
                return Refused("a back reference", start, at + digits - start);
        }
    }

    /// <summary>
    /// Whether the digits after <paramref name="start"/> name a group, as .NET reads them: a
    /// back reference where they do, an octal escape where there are two or more and they don't.
    /// </summary>
    private bool RefersBack(int start)
    {
        var digits = string.Concat(pattern.Skip(start + 1).TakeWhile(char.IsAsciiDigit));
        return digits.Length == 1 || (int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var group) && Groups().Contains(group));
    }

    /// <summary>The expression's group numbers, or none where .NET can't compile it.</summary>
    private int[] Groups()
    {
        try
        {
            return new Regex(pattern, RegexOptions.CultureInvariant).GetGroupNumbers();
        }
        catch (ArgumentException)
        {
            return [];
        }
    }

    /// <summary>Where the escape at <paramref name="start"/> ends: past <c>\xHH</c>, <c>\uHHHH</c>, <c>\cX</c> or an octal's digits, else one character.</summary>
    private int EscapeEnd(int start) => pattern[start + 1] switch
    {
        'x' => start + 4,
        'u' => start + 6,
        'c' => start + 3,
        '0' => start + 2 + pattern.Skip(start + 2).Take(2).TakeWhile(digit => digit is >= '0' and <= '7').Count(),
        _ => start + 2,
    };

    /// <summary>A bracketed class's text, read past, its subtraction or Unicode property refused.</summary>
    private string BracketText()
    {
        var start = at;
        at++;
        if (More && Next == '^')
        {
            at++;
        }
        if (More && Next == ']')
        {
            at++;
        }
        while (More && Next != ']')
        {
            RefuseInClass();
            at += Next == '\\' ? 2 : 1;
        }
        at++;
        return pattern[start..at];
    }

    /// <summary>Refuses a Unicode property or a class subtraction at the reading place inside a class.</summary>
    private void RefuseInClass()
    {
        var after = at + 1 < pattern.Length ? pattern[at + 1] : '\0';
        if (Next == '\\' && after is 'p' or 'P')
        {
            throw Refused("a Unicode property", at, pattern.IndexOf('}', at) + 1 - at);
        }
        if (Next == '-' && after == '[')
        {
            throw Refused("a class subtraction", at, pattern.IndexOf(']', at) - at + 1);
        }
    }

    /// <summary>The refusal of <paramref name="what"/>, written at <paramref name="start"/> for <paramref name="length"/> characters.</summary>
    private Refusal Refused(string what, int start, int length)
    {
        var part = pattern.Substring(start, Math.Min(length, pattern.Length - start));
        var place = pattern[..start].EnumerateRunes().Count();
        return new Refusal($"proptastic: {Dialect.Hinted("Matching()")} can't draw {what}, {part}, at {place} in {pattern}");
    }

    /// <summary>A part of an expression refused by name, told apart from a fault reading one .NET can't compile.</summary>
    internal sealed class Refusal(string message) : ArgumentException(message);
}
