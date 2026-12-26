using System;
using System.Text;
using System.Text.RegularExpressions;
using Proptastic.Report;

namespace Proptastic;

/// <summary>
/// Strings a .NET regular expression matches in full: made by <c>Strings().Matching(…)</c>. Each
/// alternative, repeat and character is one choice, so a counterexample shrinks as any other draw
/// does: to the first alternative, the fewest repeats, and each character to the simplest its class
/// holds, in strings' order. Every draw is checked against .NET's own engine.
/// </summary>
internal sealed class Matching : Domain<string>
{
    /// <summary>The expression, as written.</summary>
    private readonly string pattern;

    /// <summary>What it draws from.</summary>
    private readonly Node root;

    /// <summary>The expression anchored at both ends, which every draw must match.</summary>
    private readonly Regex whole;

    /// <summary>Strings <paramref name="pattern"/> matches, refused where .NET can't compile it or a part draws no character.</summary>
    internal Matching(string pattern)
    {
        this.pattern = pattern;
        Compiled(pattern);
        root = Parsed(pattern);
        Refuse(root);
        whole = new Regex($@"\A(?:{pattern})\z", RegexOptions.CultureInvariant);
    }

    /// <summary>
    /// Refuses <paramref name="pattern"/> where .NET can't compile it: by name where it's a part
    /// proptastic refuses anyway, such as a quantifier on a quantifier, else with .NET's reason.
    /// </summary>
    private static void Compiled(string pattern)
    {
        try
        {
            _ = new Regex(pattern, RegexOptions.CultureInvariant);
        }
        catch (ArgumentException compiled)
        {
            if (NamedRefusal(pattern) is { } refusal)
            {
                throw new ArgumentException(refusal.Message);
            }
            throw new ArgumentException($"proptastic: {Dialect.Hinted("Matching()")} needs a regular expression: {compiled.Message}", compiled);
        }
    }

    /// <summary>
    /// What <paramref name="pattern"/> draws from, its refusal an <see cref="ArgumentException"/>
    /// as every other domain's is, so no type of proptastic's own is named in what a person reads.
    /// </summary>
    private static Node Parsed(string pattern)
    {
        try
        {
            return Pattern.Parse(pattern);
        }
        catch (Pattern.Refusal refusal)
        {
            throw new ArgumentException(refusal.Message);
        }
    }

    /// <summary>The refusal naming a part of <paramref name="pattern"/>, one .NET can't compile, that draws no character; null where reading it finds none or fails first.</summary>
    private static Pattern.Refusal? NamedRefusal(string pattern)
    {
        try
        {
            Pattern.Parse(pattern);
            return null;
        }
        catch (Pattern.Refusal refusal)
        {
            return refusal;
        }
        catch (Exception reading) when (reading is ArgumentException or IndexOutOfRangeException or FormatException or OverflowException)
        {
            return null;
        }
    }

    internal override string Shape => $"Strings().Matching({Escaping.Quoted(pattern)})";

    public override string Draw(Source source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var drawn = new StringBuilder();
        DrawInto(root, source, drawn);
        return Checked(drawn.ToString());
    }

    /// <summary>
    /// <paramref name="drawn"/>, which the expression must match: one it doesn't is a bug in
    /// proptastic, and stops the run rather than check a value the property never asked for.
    /// </summary>
    internal string Checked(string drawn) =>
        whole.IsMatch(drawn)
            ? drawn
            : throw new InvalidOperationException(
                $"proptastic: Matching() drew {Escaping.Quoted(drawn)}, which {pattern} doesn't match: a bug in proptastic.");

    private static void DrawInto(Node node, Source source, StringBuilder drawn)
    {
        switch (node)
        {
            case Node.Chars chars:
                drawn.Append(chars.Class.Draw(source));
                break;
            case Node.Fixed text:
                drawn.Append(text.Text);
                break;
            case Node.Sequence sequence:
                foreach (var part in sequence.Parts)
                {
                    DrawInto(part, source, drawn);
                }
                break;
            case Node.Either either:
                DrawInto(either.Alternatives[(int)source.Even((ulong)either.Alternatives.Count - 1)], source, drawn);
                break;
            case Node.Repeat repeat:
                Repeated(repeat, source, drawn);
                break;
        }
    }

    /// <summary>A repeat's least, then each time more with a flag, as a string's characters are: so its least and about 7 more, and with no most at most 100 more.</summary>
    private static void Repeated(Node.Repeat repeat, Source source, StringBuilder drawn)
    {
        var most = repeat.Most ?? repeat.Least + Sizing.MaxSize;
        for (var times = 0; times < repeat.Least || (times < most && source.Flag(Sizing.MoreChance)); times++)
        {
            DrawInto(repeat.Node, source, drawn);
        }
    }

    /// <summary>Refuses a class that holds no character, which nothing could draw.</summary>
    private void Refuse(Node node)
    {
        switch (node)
        {
            case Node.Chars { Class.Count: 0 }:
                throw new ArgumentException($"proptastic: {Dialect.Hinted("Matching()")} can't draw a class that holds no character in {pattern}");
            case Node.Sequence sequence:
                Array.ForEach([.. sequence.Parts], Refuse);
                break;
            case Node.Either either:
                Array.ForEach([.. either.Alternatives], Refuse);
                break;
            case Node.Repeat repeat:
                Refuse(repeat.Node);
                break;
        }
    }
}
