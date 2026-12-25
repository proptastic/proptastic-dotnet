using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Proptastic.Specs;

/// <summary>Why a spec can't be followed: what's wrong, and where.</summary>
internal sealed class NotFollowable(string reason) : Exception(reason);

/// <summary>
/// A token of a TLA+ expression, where it is in the source, and whether it's the first on its
/// line: TLA+ reads a bulleted <c>\/</c> list by its columns.
/// </summary>
internal sealed record Token(string Text, int Start, int End, int Line, int Column, bool First)
{
    internal bool Is(string text) => Text == text;

    /// <summary>Whether it's a name: it starts with a letter or <c>_</c>.</summary>
    internal bool Identifier => Text.Length > 0 && (char.IsAsciiLetter(Text[0]) || Text[0] == '_');
}

/// <summary>TLA+ source as tokens, comments blanked out first so every column stays where it was.</summary>
internal static class Tokens
{
    /// <summary>The operators of more than one character a token can be, longest first.</summary>
    private static readonly string[] Operators = ["\\/", "/\\", "<<", ">>", "=="];

    /// <summary>The source with each comment's characters, all but its line breaks, turned to spaces.</summary>
    internal static string Uncommented(string source)
    {
        var text = source.ToCharArray();
        for (var at = 0; at + 1 < text.Length; at++)
        {
            if (CommentEnd(text, at) is { } end)
            {
                for (var place = at; place < end; place++)
                {
                    text[place] = text[place] == '\n' ? '\n' : ' ';
                }
            }
        }
        return new string(text);
    }

    /// <summary>Where the comment starting at <paramref name="at"/> ends, if one does: after its <c>*)</c>, or at its line's end.</summary>
    private static int? CommentEnd(char[] text, int at)
    {
        if (text[at] == '(' && text[at + 1] == '*')
        {
            for (var close = at + 2; close + 1 < text.Length; close++)
            {
                if (text[close] == '*' && text[close + 1] == ')')
                {
                    return close + 2;
                }
            }
            return null;
        }
        if (text[at] == '\\' && text[at + 1] == '*')
        {
            var end = Array.IndexOf(text, '\n', at);
            return end < 0 ? text.Length : end;
        }
        return null;
    }

    /// <summary>Every token of <paramref name="source"/>, which has no comments.</summary>
    internal static List<Token> Of(string source)
    {
        var tokens = new List<Token>();
        var (line, lineStart, lastLine) = (1, 0, 0);
        var at = 0;
        while (at < source.Length)
        {
            var character = source[at];
            if (character == '\n')
            {
                line++;
                lineStart = at + 1;
            }
            if (char.IsWhiteSpace(character))
            {
                at++;
                continue;
            }
            var length = Length(source, at);
            tokens.Add(new Token(source.Substring(at, length), at, at + length, line, at - lineStart, line != lastLine));
            lastLine = line;
            at += length;
        }
        return tokens;
    }

    /// <summary>How long the token at <paramref name="at"/> is: an operator, a <c>\</c> word, a name, digits, a string, or one character.</summary>
    internal static int Length(string source, int at)
    {
        if (Operators.FirstOrDefault(op => string.CompareOrdinal(source, at, op, 0, op.Length) == 0) is { } found)
        {
            return found.Length;
        }
        var first = source[at];
        if (first == '\\')
        {
            return Word(source, at, 1, char.IsAsciiLetter);
        }
        if (char.IsAsciiLetter(first) || first == '_')
        {
            return Word(source, at, 0, character => char.IsAsciiLetterOrDigit(character) || character == '_');
        }
        if (char.IsAsciiDigit(first))
        {
            return Word(source, at, 0, char.IsAsciiDigit);
        }
        return first == '"' && Closing(source, at + 1) is { } close ? close - at + 1 : 1;
    }

    /// <summary>How long the word at <paramref name="at"/> is: <paramref name="from"/> characters, then each <paramref name="inside"/> holds of.</summary>
    private static int Word(string source, int at, int from, Func<char, bool> inside)
    {
        var end = at + from;
        while (end < source.Length && inside(source[end]))
        {
            end++;
        }
        return end - at;
    }

    /// <summary>Where the string whose text starts at <paramref name="from"/> closes: its first quote no backslash escapes.</summary>
    private static int? Closing(string source, int from)
    {
        var escaped = false;
        for (var place = from; place < source.Length; place++)
        {
            if (source[place] == '"' && !escaped)
            {
                return place;
            }
            escaped = source[place] == '\\' && !escaped;
        }
        return null;
    }
}

/// <summary>
/// A spec's next-state relation, in the one shape proptastic can add a history variable to:
/// actions joined by <c>\/</c>, each perhaps under <c>\E</c>. Each action, written again, also
/// records itself and its arguments in <c>last</c>.
/// </summary>
internal abstract record Next
{
    /// <summary>Words that start an expression, never an action.</summary>
    internal static readonly HashSet<string> Keywords =
    [
        "IF", "THEN", "ELSE", "LET", "IN", "CASE", "OTHER", "UNCHANGED", "TRUE", "FALSE", "ENABLED", "CHOOSE", "EXCEPT", "DOMAIN", "SUBSET", "UNION",
    ];

    /// <summary>Any of several: <c>A \/ B</c>.</summary>
    internal sealed record Any(IReadOnlyList<Next> Choices) : Next
    {
        public bool Equals(Any? other) => other is not null && Choices.SequenceEqual(other.Choices);

        public override int GetHashCode() => Choices.Count;
    }

    /// <summary><c>\E o \in Orders : body</c>: the binders as the spec wrote them, and the body.</summary>
    internal sealed record Exists(string Binders, Next Body) : Next;

    /// <summary><c>Reserve(o)</c>, or <c>Write</c>: an action, and its arguments as the spec wrote them.</summary>
    internal sealed record Action(string Name, string Arguments) : Next;

    /// <summary>The relation written again, each action recording itself in <c>last</c>.</summary>
    internal string Followed => this switch
    {
        Any any => "(" + string.Join(" \\/ ", any.Choices.Select(choice => choice.Followed)) + ")",
        Exists exists => $"(\\E {exists.Binders} : {exists.Body.Followed})",
        Action { Arguments: "" } action => $"({action.Name} /\\ last' = <<\"{action.Name}\">>)",
        Action action => $"({action.Name}({action.Arguments}) /\\ last' = <<\"{action.Name}\", {action.Arguments}>>)",
        _ => throw new InvalidOperationException(),
    };

    /// <summary>The actions it's made of, by name, in the order it has them.</summary>
    internal IEnumerable<string> Actions => this switch
    {
        Any any => any.Choices.SelectMany(choice => choice.Actions),
        Exists exists => exists.Body.Actions,
        Action action => [action.Name],
        _ => [],
    };
}

/// <summary>Reads a relation's tokens into a <see cref="Next"/>, or says where it isn't that shape. A bulleted list is read by its column, as TLA+ reads it.</summary>
internal sealed class NextParser(string source, IReadOnlyList<Token> tokens)
{
    private int at;

    /// <summary>The whole relation.</summary>
    internal Next Parse()
    {
        var next = Disjunction(null);
        return at == tokens.Count ? next : throw Unexpected();
    }

    private Token? Current => at < tokens.Count ? tokens[at] : null;

    /// <summary><c>A \/ B</c>, or a bulleted list, its items ending at column <paramref name="limit"/> when it's in one.</summary>
    private Next Disjunction(int? limit)
    {
        if (Peek("\\/"))
        {
            return Bullets(limit);
        }
        var choices = new List<Next> { Term(limit) };
        while (Peek("\\/") && !Ends(limit))
        {
            at++;
            choices.Add(Term(limit));
        }
        return OneOrAll(choices);
    }

    /// <summary><c>\/ A \/ B</c>, a bullet each, at the first bullet's column.</summary>
    private Next Bullets(int? limit)
    {
        var column = tokens[at].Column;
        var choices = new List<Next>();
        do
        {
            at++;
            choices.Add(Disjunction(column));
        }
        while (Current is { First: true } token && token.Is("\\/") && token.Column == column);
        return Ends(limit) ? OneOrAll(choices) : throw Unexpected();
    }

    /// <summary>An action, a <c>\E</c> over a relation, or a relation in brackets.</summary>
    private Next Term(int? limit)
    {
        if (Ends(limit) || Current is not { } token)
        {
            throw new NotFollowable("Next ends where an action was expected");
        }
        if (token.Is("\\E"))
        {
            at++;
            var binders = Until(":");
            return new Next.Exists(binders, Disjunction(limit));
        }
        if (token.Is("("))
        {
            at++;
            var inside = Disjunction(null);
            Expect(")");
            return inside;
        }
        if (!token.Identifier || Next.Keywords.Contains(token.Text))
        {
            throw Unexpected();
        }
        at++;
        return new Next.Action(token.Text, Peek("(") ? Arguments() : "");
    }

    /// <summary>The source up to <paramref name="end"/> at depth zero, which is read too.</summary>
    private string Until(string end)
    {
        var from = at;
        var depth = 0;
        while (Current is { } token && (depth != 0 || !token.Is(end)))
        {
            depth += token.Text is "(" or "[" or "{" or "<<" ? 1 : token.Text is ")" or "]" or "}" or ">>" ? -1 : 0;
            at++;
        }
        if (from == at || at == tokens.Count)
        {
            throw Unexpected();
        }
        var text = source[tokens[from].Start..tokens[at - 1].End];
        at++;
        return string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary><c>(o, p)</c>: what's inside the brackets.</summary>
    private string Arguments()
    {
        at++;
        if (Peek(")"))
        {
            at++;
            return "";
        }
        return Until(")");
    }

    private void Expect(string text)
    {
        if (!Peek(text))
        {
            throw Unexpected();
        }
        at++;
    }

    private bool Peek(string text) => Current?.Is(text) ?? false;

    /// <summary>Whether the next token ends an item of a list at column <paramref name="limit"/>, or there's none.</summary>
    private bool Ends(int? limit) => Current is not { } token || token.Is(")") || (limit is { } column && token.First && token.Column <= column);

    private NotFollowable Unexpected() =>
        Current is { } token
            ? new NotFollowable($"Next has `{token.Text}` at line {token.Line}, where it can have only actions joined by \\/, each perhaps under \\E")
            : new NotFollowable("Next ends early");

    private static Next OneOrAll(List<Next> choices) => choices.Count == 1 ? choices[0] : new Next.Any(choices);
}

/// <summary>
/// The module TLC checks so a stateful test can follow a spec, <c>&lt;Spec&gt;Followed</c>: the
/// spec as its author wrote it with a history variable proptastic adds (decision 34). <c>last</c>
/// records each step's action and arguments, <c>last' = &lt;&lt;"Reserve", A&gt;&gt;</c>, so the
/// state graph says which step each edge is, and a step the code silently drops can't pass for one
/// the spec didn't take. It records the past and constrains nothing, so the spec allows the same
/// behaviour of its own variables. A spec that keeps <c>last</c> itself is checked as it is. The
/// spec's <c>Next</c> must be actions joined by <c>\/</c>, each perhaps under <c>\E</c>; any other
/// shape is refused, saying where.
/// </summary>
internal sealed record FollowedModule
{
    /// <summary>The names proptastic adds: to the module TLC checks, the one it dumps the graph of, and the one it judges a property's steps by when there's no graph.</summary>
    internal static readonly HashSet<string> Adds =
    [
        "last", "FollowedInit", "FollowedNext", "FollowedTLC", "FollowedStates", "traced", "TracedStates", "TracedLasts", "TracedSteps", "TracedInit",
        "TracedNext", "TracedVerdict", "TracedJudged",
    ];

    /// <summary>The most states a graph is dumped with: about 3 MB of <c>.dot</c>, as much as is worth committing (decision 110).</summary>
    internal const int MostStates = 10_000;

    internal const string MostStatesSaid = "10,000";

    private FollowedModule(string name, string module, string config, IReadOnlyList<string> actions) =>
        (Name, Module, Config, Actions) = (name, module, config, actions);

    /// <summary>The module's name, <c>&lt;Spec&gt;Followed</c>.</summary>
    internal string Name { get; }

    internal string Module { get; }

    internal string Config { get; }

    /// <summary>The actions <c>last</c> names, in the order <c>Next</c> has them: none when the spec keeps it itself.</summary>
    internal IReadOnlyList<string> Actions { get; }

    /// <summary>The module and config TLC checks for <paramref name="spec"/>, given the config it's checked with, which names its <c>INIT</c> and <c>NEXT</c>; refused when the spec can't be followed.</summary>
    internal static FollowedModule Of(string spec, string config)
    {
        var source = Tokens.Uncommented(spec);
        var tokens = Tokens.Of(source);
        var module = ModuleName(tokens);
        var name = module + "Followed";
        if (DeclaresLast(tokens))
        {
            return new(name, Header(name, module) + "====\n", config, []);
        }
        RefuseClashes(tokens);
        var initial = Configured(config, "INIT");
        var relation = new NextParser(source, Definition(tokens, Configured(config, "NEXT"))).Parse();
        var text = Header(name, module) + $"VARIABLE last\n\nFollowedInit == {initial} /\\ last = <<\"Init\">>\n\nFollowedNext == {relation.Followed}\n====\n";
        return new(name, text, Replaced(Replaced(config, "INIT", "FollowedInit"), "NEXT", "FollowedNext"), [.. relation.Actions.Distinct()]);
    }

    /// <summary>The module TLC dumps this one's graph from, <c>&lt;Spec&gt;Graph</c>: the same states and steps, and an invariant that stops TLC past <see cref="MostStates"/>.</summary>
    internal FollowedModule Graph
    {
        get
        {
            var spec = Name[..^"Followed".Length];
            var module = $"---- MODULE {spec}Graph ----\n\\* Written by proptastic: spec {spec}'s graph, dumped only up to {MostStatesSaid} states.\n"
                + $"EXTENDS {Name}\n\nFollowedTLC == INSTANCE TLC\n\nFollowedStates == FollowedTLC!TLCGet(\"distinct\") <= {MostStates}\n====\n";
            return new(spec + "Graph", module, Config + "INVARIANT FollowedStates\n", Actions);
        }
    }

    /// <summary>The operator its config names after <paramref name="keyword"/>, <c>NEXT FollowedNext</c>.</summary>
    internal string Configured(string keyword) => Configured(Config, keyword);

    private static string Header(string name, string module) =>
        $"---- MODULE {name} ----\n\\* Written by proptastic: spec {module}, as checked for a stateful test.\nEXTENDS {module}\n\n";

    /// <summary><paramref name="config"/> with the name after its first <paramref name="keyword"/> as a word of its own replaced by <paramref name="name"/>.</summary>
    internal static string Replaced(string config, string keyword, string name)
    {
        for (var at = config.IndexOf(keyword, StringComparison.Ordinal); at >= 0; at = config.IndexOf(keyword, at + 1, StringComparison.Ordinal))
        {
            if (at > 0 && Tla.InWord(config[at - 1]))
            {
                continue;
            }
            var after = at + keyword.Length;
            var start = after;
            while (start < config.Length && char.IsWhiteSpace(config[start]))
            {
                start++;
            }
            var end = start;
            while (end < config.Length && Tla.InWord(config[end]))
            {
                end++;
            }
            if (start > after && end > start)
            {
                return config[..start] + name + config[end..];
            }
        }
        return config;
    }

    private static string ModuleName(List<Token> tokens) =>
        tokens.Zip(tokens.Skip(1)).FirstOrDefault(pair => pair.First.Is("MODULE") && pair.Second.Identifier).Second?.Text
        ?? throw new NotFollowable("the spec has no MODULE line");

    /// <summary>Whether a <c>VARIABLE</c> or <c>VARIABLES</c> declaration names <c>last</c>.</summary>
    private static bool DeclaresLast(List<Token> tokens) =>
        Enumerable.Range(0, tokens.Count).Any(at => (tokens[at].Is("VARIABLE") || tokens[at].Is("VARIABLES")) && Declared(tokens, at + 1).Contains("last"));

    /// <summary>The names a declaration lists from token <paramref name="from"/>: <c>a, b, c</c>.</summary>
    private static List<string> Declared(List<Token> tokens, int from)
    {
        var names = new List<string>();
        for (var at = from; at < tokens.Count && tokens[at].Identifier; at += 2)
        {
            names.Add(tokens[at].Text);
            if (at + 1 >= tokens.Count || !tokens[at + 1].Is(","))
            {
                break;
            }
        }
        return names;
    }

    private static void RefuseClashes(List<Token> tokens)
    {
        if (tokens.FirstOrDefault(token => Adds.Contains(token.Text)) is { } token)
        {
            throw new NotFollowable($"the spec uses `{token.Text}` at line {token.Line}, a name proptastic adds");
        }
    }

    /// <summary>The operator the config names after <paramref name="keyword"/>: <c>INIT Init</c>; refused for a <c>SPECIFICATION</c>, which proptastic can't add a history variable to.</summary>
    private static string Configured(string config, string keyword)
    {
        var words = Words.Of(Tokens.Uncommented(config));
        string? named = null;
        foreach (var (one, next) in words.Zip(words.Skip(1)))
        {
            if (one == "SPECIFICATION")
            {
                throw new NotFollowable("the config names a SPECIFICATION: name its INIT and NEXT instead, which proptastic can add a history variable to");
            }
            named = one == keyword ? next : named;
        }
        return named ?? throw new NotFollowable($"the config names no {keyword}");
    }

    /// <summary>The tokens of <paramref name="name"/>'s definition, from after its <c>==</c> to the next definition.</summary>
    private static List<Token> Definition(List<Token> tokens, string name)
    {
        var start = Enumerable.Range(0, Math.Max(tokens.Count - 1, 0))
            .FirstOrDefault(at => tokens[at].Is(name) && tokens[at].First && tokens[at].Column == 0 && tokens[at + 1].Is("=="), -1);
        if (start < 0)
        {
            throw new NotFollowable($"the spec has no definition `{name} ==` at the start of a line");
        }
        return [.. tokens.Skip(start + 2).TakeWhile(token => !StartsDefinition(token))];
    }

    /// <summary>Whether <paramref name="token"/> starts the next definition, or the module's end: first on its line, at its start, a name, <c>====</c> or <c>----</c>.</summary>
    private static bool StartsDefinition(Token token) =>
        token.First && token.Column == 0 && (token.Text[0] is '=' or '-' || token.Identifier);

    /// <summary>Its text, for a test to read.</summary>
    public override string ToString() => new StringBuilder(Name).Append(": ").Append(string.Join(", ", Actions)).ToString();
}
