using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Proptastic.Specs;

/// <summary>TLC's text read as a value: <c>&lt;&lt;"Reserve", A&gt;&gt;</c>, <c>(A :&gt; "new" @@ B :&gt; "new")</c>, <c>[a |-&gt; 1]</c>, <c>{1, 2}</c>, <c>"text"</c>, <c>TRUE</c>, <c>-3</c>, or a model value's name.</summary>
internal sealed class TlaReader
{
    private readonly string text;
    private int at;

    private TlaReader(string text) => this.text = text;

    /// <summary><paramref name="text"/> as a value; it throws a <see cref="NotTla"/> where it isn't one.</summary>
    internal static Tla Read(string text)
    {
        var reader = new TlaReader(text);
        var value = reader.Value();
        reader.Space();
        return reader.at == text.Length ? value : throw reader.Wrong("the end");
    }

    private char? Current => at < text.Length ? text[at] : null;

    private Tla Value()
    {
        if (Take("<<"))
        {
            return new Tla.Seq(Items(">>"));
        }
        switch (Current)
        {
            case '{':
                at++;
                return new Tla.SetOf(Items("}"));
            case '(':
                return Function();
            case '[':
                return Record();
            case '"':
                return Quoted();
            default:
                return Word();
        }
    }

    private List<Tla> Items(string close)
    {
        var items = new List<Tla>();
        if (Take(close))
        {
            return items;
        }
        do
        {
            items.Add(Value());
        }
        while (Take(","));
        Expect(close);
        return items;
    }

    /// <summary><c>(a :&gt; 1 @@ b :&gt; 2)</c>, or a value in brackets.</summary>
    private Tla Function()
    {
        at++;
        var entries = new List<(string, Tla)>();
        do
        {
            var key = Value();
            if (!Take(":>"))
            {
                Expect(")");
                return key;
            }
            entries.Add((key.Plainly, Value()));
        }
        while (Take("@@"));
        Expect(")");
        return Tla.Sorted(entries);
    }

    /// <summary><c>[a |-&gt; 1, b |-&gt; 2]</c>.</summary>
    private Tla.Map Record()
    {
        at++;
        if (Take("]"))
        {
            return new Tla.Map([]);
        }
        var entries = new List<(string, Tla)>();
        do
        {
            Space();
            var field = Name();
            Expect("|->");
            entries.Add((field, Value()));
        }
        while (Take(","));
        Expect("]");
        return Tla.Sorted(entries);
    }

    /// <summary><c>"text"</c>, a backslash escaping the character after it.</summary>
    private Tla.Text Quoted()
    {
        at++;
        var said = new StringBuilder();
        while (Current is { } character)
        {
            at++;
            if (character == '"')
            {
                return new Tla.Text(said.ToString());
            }
            if (character == '\\')
            {
                said.Append(Current);
                at++;
                continue;
            }
            said.Append(character);
        }
        at = text.Length;
        throw Wrong("'\"'");
    }

    /// <summary>A number, <c>TRUE</c>, <c>FALSE</c>, or a model value's name.</summary>
    private Tla Word() => Name() switch
    {
        var number when Tla.Whole(number) => new Tla.Number(number),
        "TRUE" => new Tla.Bool(true),
        "FALSE" => new Tla.Bool(false),
        var name => new Tla.Text(name),
    };

    private string Name()
    {
        var start = at;
        while (Current is { } character && (Tla.InWord(character) || character == '-'))
        {
            at++;
        }
        return at > start ? text[start..at] : throw Wrong("a value");
    }

    private void Space()
    {
        while (Current is { } character && char.IsWhiteSpace(character))
        {
            at++;
        }
    }

    private bool Take(string token)
    {
        Space();
        if (string.CompareOrdinal(text, at, token, 0, token.Length) != 0)
        {
            return false;
        }
        at += token.Length;
        return true;
    }

    private void Expect(string token)
    {
        if (!Take(token))
        {
            throw Wrong($"'{token}'");
        }
    }

    /// <summary>What's wrong, where: the place counted in bytes of UTF-8, as every edition counts it.</summary>
    private NotTla Wrong(string expected) =>
        new($"not a TLA+ value: expected {expected} at {Encoding.UTF8.GetByteCount(text.AsSpan(0, at))} of {text}");
}

/// <summary>TLA+ values written back for TLC, and how two states differ.</summary>
internal static class TlaWriting
{
    /// <summary>
    /// The value written back as TLA+, for TLC to read: a number as its digits, a string quoted,
    /// but a model value of <paramref name="models"/> bare; a set <c>{…}</c>, a sequence
    /// <c>&lt;&lt;…&gt;&gt;</c>, and a function <c>(A :&gt; "new" @@ B :&gt; "new")</c>, a key of
    /// digits as a number. Refused for a value TLA+ has none of.
    /// </summary>
    internal static string Written(this Tla value, IReadOnlyList<string> models) => value switch
    {
        Tla.Bool truth => truth.Value ? "TRUE" : "FALSE",
        Tla.Number number => number.Digits,
        Tla.Text text => models.Contains(text.Value) ? text.Value : Quoted(text.Value),
        Tla.SetOf set => "{" + string.Join(", ", set.Members.Select(member => member.Written(models))) + "}",
        Tla.Seq seq => "<<" + string.Join(", ", seq.Items.Select(item => item.Written(models))) + ">>",
        Tla.Map { Entries.Count: 0 } => "[key \\in {} |-> 0]",
        Tla.Map map => "(" + string.Join(" @@ ", map.Entries.Select(entry => Key(entry.Key, models) + " :> " + entry.Value.Written(models))) + ")",
        _ => throw new NotTla($"TLA+ has no value {value.Plainly}"),
    };

    private static string Key(string key, IReadOnlyList<string> models) => Tla.Whole(key) || models.Contains(key) ? key : Quoted(key);

    /// <summary><c>"text"</c>, its backslashes and quotes escaped as TLA+ reads them.</summary>
    internal static string Quoted(string text) => "\"" + text.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal) + "\"";

    /// <summary>
    /// Each of <paramref name="to"/>'s variables that differs from <paramref name="from"/>'s, by
    /// name, down to the value that does: <c>reserved 15 → 30</c>, <c>status[B] rejected → approved</c>.
    /// A function or a record with the same keys, and a sequence of the same length, are told apart
    /// key by key; anything else as a whole.
    /// </summary>
    internal static List<string> Differences(IReadOnlyDictionary<string, Tla> from, IReadOnlyDictionary<string, Tla> to)
    {
        var found = new List<string>();
        foreach (var name in to.Keys.Order(StringComparer.Ordinal))
        {
            Differ(found, name, from.GetValueOrDefault(name), to[name]);
        }
        return found;
    }

    private static void Differ(List<string> found, string path, Tla? from, Tla to)
    {
        if (from is null)
        {
            found.Add($"{path} null → {to.Plainly}");
            return;
        }
        if (!Tla.Allows(from, to))
        {
            DifferInside(found, path, from, to);
        }
    }

    /// <summary>Where <paramref name="from"/> and <paramref name="to"/>, values that differ, differ: inside a map with the same keys, or a sequence as long, each entry; else the whole.</summary>
    private static void DifferInside(List<string> found, string path, Tla from, Tla to)
    {
        switch (from, to)
        {
            case (Tla.Map before, Tla.Map after) when before.Entries.Select(entry => entry.Key).SequenceEqual(after.Entries.Select(entry => entry.Key)):
                foreach (var (was, now) in before.Entries.Zip(after.Entries))
                {
                    Differ(found, $"{path}[{was.Key}]", was.Value, now.Value);
                }
                break;
            case (Tla.Seq before, Tla.Seq after) when before.Items.Count == after.Items.Count:
                for (var place = 0; place < before.Items.Count; place++)
                {
                    Differ(found, $"{path}[{place + 1}]", before.Items[place], after.Items[place]);
                }
                break;
            default:
                found.Add($"{path} {from.Plainly} → {to.Plainly}");
                break;
        }
    }

    /// <summary>
    /// <c>allowed …</c>, <c>did …</c> and, nearest the state the code reached, <c>differs …</c>:
    /// what the spec allowed from where the run was, what the code did, and what differs; with
    /// nothing allowed, what <c>changed</c> from the state before the step.
    /// </summary>
    internal static string Detail(IReadOnlyList<IReadOnlyDictionary<string, Tla>> allowed, IReadOnlyList<IReadOnlyDictionary<string, Tla>> before, IReadOnlyDictionary<string, Tla> did)
    {
        var said = allowed.Count == 0 ? "nothing: the spec has no such step here" : string.Join(" or ", allowed.Select(Tla.Variables));
        var (label, nearest) = allowed.Count == 0 ? ("changed", before) : ("differs", allowed);
        var found = nearest.Select(spec => Differences(spec, did)).Where(differs => differs.Count > 0).MinBy(differs => differs.Count);
        var differs = found is null ? "" : $"\n  {label} " + string.Join(" · ", found);
        return $"  allowed {said}\n  did     {Tla.Variables(did)}{differs}";
    }
}
