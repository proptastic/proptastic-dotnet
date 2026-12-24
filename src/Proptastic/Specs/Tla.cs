using System;
using System.Collections.Generic;
using System.Linq;
using Proptastic.Modelling;

namespace Proptastic.Specs;

/// <summary>Why TLC's text isn't a value proptastic can read, or a value isn't one TLA+ has.</summary>
internal sealed class NotTla(string reason) : Exception(reason);

/// <summary>
/// A TLA+ value as TLC prints it, and a state's value as the code gives it, in one form both are
/// compared in (the <c>tlaValues</c> binding, E30): a number by its digits, a string or a model
/// value as its text, a boolean, a sequence, a set, and a function or a record as its keys' text
/// and values, sorted by key. The code's values are written as a model's JSON writes them; they're
/// compared by the spec's own value, so a TLA+ set is the same as an array holding its members,
/// each once, in any order.
/// </summary>
internal abstract record Tla
{
    /// <summary>A whole number, its digits.</summary>
    internal sealed record Number(string Digits) : Tla;

    /// <summary>A string, or a model value, by its text.</summary>
    internal sealed record Text(string Value) : Tla;

    internal sealed record Bool(bool Value) : Tla;

    /// <summary>A sequence, or an array the code gave.</summary>
    internal sealed record Seq(IReadOnlyList<Tla> Items) : Tla
    {
        public bool Equals(Seq? other) => other is not null && Items.SequenceEqual(other.Items);

        public override int GetHashCode() => Items.Count;
    }

    /// <summary>A set, in the order it was read.</summary>
    internal sealed record SetOf(IReadOnlyList<Tla> Members) : Tla
    {
        public bool Equals(SetOf? other) => other is not null && Members.SequenceEqual(other.Members);

        public override int GetHashCode() => Members.Count;
    }

    /// <summary>A function or a record, each key as its text, sorted by it.</summary>
    internal sealed record Map(IReadOnlyList<(string Key, Tla Value)> Entries) : Tla
    {
        public bool Equals(Map? other) => other is not null && Entries.SequenceEqual(other.Entries);

        public override int GetHashCode() => Entries.Count;
    }

    /// <summary>A value TLA+ has none of, as the code's JSON shows it: <c>null</c>, or a number with a fraction.</summary>
    internal sealed record Other(string Shown) : Tla;

    /// <summary>A function or a record, its keys sorted, the last of a key given twice kept.</summary>
    internal static Map Sorted(IEnumerable<(string Key, Tla Value)> entries)
    {
        var last = new Dictionary<string, Tla>();
        foreach (var (key, value) in entries)
        {
            last[key] = value;
        }
        return new Map([.. last.OrderBy(entry => entry.Key, StringComparer.Ordinal).Select(entry => (entry.Key, entry.Value))]);
    }

    /// <summary>The code's value, as a model's JSON wrote it.</summary>
    internal static Tla Of(ModelJson json) => json switch
    {
        ModelJson.Literal { Value: "true" } => new Bool(true),
        ModelJson.Literal { Value: "false" } => new Bool(false),
        ModelJson.Whole whole => new Number(whole.Line),
        ModelJson.Str text => new Text(text.Value),
        ModelJson.Arr array => new Seq([.. array.Each.Select(Of)]),
        ModelJson.SetOf set => new SetOf([.. set.Each.Select(Of)]),
        ModelJson.Obj obj => Sorted(obj.Members.Select(member => (member.Name, Of(member.Value)))),
        _ => new Other(json.Shown),
    };

    /// <summary><c>{A=approved, B=new}</c>, <c>[1, 2]</c>, <c>80</c>, <c>approved</c>: the value, for people.</summary>
    internal string Plainly => this switch
    {
        Number number => number.Digits,
        Text text => text.Value,
        Other other => other.Shown,
        Bool truth => truth.Value ? "true" : "false",
        Seq seq => "[" + string.Join(", ", seq.Items.Select(item => item.Plainly)) + "]",
        SetOf set => "[" + string.Join(", ", set.Members.Select(member => member.Plainly)) + "]",
        Map map => "{" + string.Join(", ", map.Entries.Select(entry => $"{entry.Key}={entry.Value.Plainly}")) + "}",
        _ => "",
    };

    /// <summary>
    /// Whether the code's value <paramref name="code"/> is the spec's <paramref name="spec"/>: a set
    /// the same members, each once, in any order; a sequence the same items in order; a function or
    /// a record the same keys, each its value; anything else the same value. A function and a
    /// sequence with nothing in them are the same, as TLA+ prints either as <c>&lt;&lt;&gt;&gt;</c>.
    /// </summary>
    internal static bool Allows(Tla spec, Tla code) => (spec, code) switch
    {
        (SetOf members, Seq or SetOf) => Same(members.Members, Each(code), Allows),
        (Seq said, Seq items) => said.Items.Count == items.Items.Count && said.Items.Zip(items.Items).All(pair => Allows(pair.First, pair.Second)),
        (Map said, Map entries) => said.Entries.Count == entries.Entries.Count
            && said.Entries.Zip(entries.Entries).All(pair => pair.First.Key == pair.Second.Key && Allows(pair.First.Value, pair.Second.Value)),
        (Seq none, Map empty) => none.Items.Count == 0 && empty.Entries.Count == 0,
        (Map empty, Seq none) => none.Items.Count == 0 && empty.Entries.Count == 0,
        (Other, _) => false,
        _ => spec == code,
    };

    /// <summary>Whether <paramref name="members"/> and <paramref name="items"/> are the same members, each once, as <paramref name="matches"/> says.</summary>
    internal static bool Same(IReadOnlyList<Tla> members, IReadOnlyList<Tla> items, Func<Tla, Tla, bool> matches) =>
        items.Count == members.Count
        && members.All(member => items.Any(item => matches(member, item)))
        && items.All(item => members.Any(member => matches(member, item)));

    private static IReadOnlyList<Tla> Each(Tla value) => value switch
    {
        Seq seq => seq.Items,
        SetOf set => set.Members,
        _ => [],
    };

    /// <summary>Whether the code's <paramref name="state"/> is the spec's state <paramref name="spec"/>: each variable the code names has the spec's value, the spec's others left out.</summary>
    internal static bool IsState(IReadOnlyDictionary<string, Tla> spec, IReadOnlyDictionary<string, Tla> state) =>
        state.All(variable => spec.TryGetValue(variable.Key, out var expected) && Allows(expected, variable.Value));

    /// <summary><c>position = 80, status = {A=approved, B=new}</c>: a state's variables, for people, by name.</summary>
    internal static string Variables(IReadOnlyDictionary<string, Tla> state) =>
        string.Join(", ", state.OrderBy(variable => variable.Key, StringComparer.Ordinal).Select(variable => $"{variable.Key} = {variable.Value.Plainly}"));

    /// <summary><c>{i=0, j=1}</c>: a state, for people.</summary>
    internal static string Plain(IReadOnlyDictionary<string, Tla> state) => Sorted(state.Select(variable => (variable.Key, variable.Value))).Plainly;

    /// <summary>Whether <paramref name="text"/> is a whole number: digits, perhaps after a <c>-</c>.</summary>
    internal static bool Whole(string text)
    {
        var digits = text.StartsWith('-') ? text[1..] : text;
        return digits.Length > 0 && digits.All(char.IsAsciiDigit);
    }

    /// <summary>Whether <paramref name="character"/> is a letter, a digit or <c>_</c>, as a TLA+ name's characters are.</summary>
    internal static bool InWord(char character) => char.IsLetterOrDigit(character) || character == '_';
}
