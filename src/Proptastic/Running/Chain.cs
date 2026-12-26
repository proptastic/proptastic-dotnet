using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection;
using Proptastic.Report;

namespace Proptastic.Running;

/// <summary>A pinned example: its values, one for each draw, and where it came from, if said.</summary>
internal sealed record Example(object?[] Values, string? Via = null);

/// <summary>One draw of a property: how it's drawn, the name its domain gives it, and its shape.</summary>
internal sealed record Drawing(Func<Source, object?> Draw, string? Name, string Shape)
{
    internal static Drawing Of<T>(Domain<T> domain) => new(source => source.Draw(domain, Label.Draw), domain.Name, domain.Shape);
}

/// <summary>What a property's chain says before its check, the same at every arity: its examples, seed, tries, corpus id and how it tries.</summary>
internal sealed record Chain(IReadOnlyList<Drawing> Draws)
{
    /// <summary>The examples, in the order written.</summary>
    internal IReadOnlyList<Example> Examples { get; init; } = [];

    /// <summary>The seed the chain says, if it says one.</summary>
    internal Seed? Seed { get; init; }

    /// <summary>The tries the chain says, if it says how many.</summary>
    internal int? Tries { get; init; }

    /// <summary>The key of the property's corpus the chain says with <c>.Id(…)</c>, in place of its test's id.</summary>
    internal string? Id { get; init; }

    /// <summary>Whether the chain says <c>.Exhaustively()</c>: every value the draws can take, in place of random tries.</summary>
    internal bool Exhaustively { get; init; }

    /// <summary>The health checks the chain says are fine, each with why.</summary>
    internal ImmutableDictionary<string, string> Allowed { get; init; } = ImmutableDictionary<string, string>.Empty;

    internal static Chain Of(params Drawing[] draws) => new(draws);

    /// <summary>The chain with <paramref name="name"/> as its corpus's key, refused where a folder's name couldn't hold it.</summary>
    internal Chain Keyed(string name) => this with { Id = Keys.Checked(name) };

    /// <summary>The chain with the health check <paramref name="check"/> said to be fine, for <paramref name="why"/>; refused where it's no check.</summary>
    internal Chain Allowing(string check, string why) => this with { Allowed = Allowed.SetItem(Health.Named(check), why) };

    /// <summary>The chain with one more example.</summary>
    internal Chain Example(params object?[] values) => this with { Examples = [.. Examples, new Example(values)] };

    /// <summary>The chain with the example before saying where it came from.</summary>
    internal Chain Via(string text) => this with { Examples = Saying(Examples, text) };

    /// <summary><paramref name="examples"/> with the last saying where it came from, <paramref name="text"/>; refused where there's none.</summary>
    internal static ImmutableList<Example> Saying(IReadOnlyList<Example> examples, string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return examples is [.., var last]
            ? [.. examples.Take(examples.Count - 1), last with { Via = text }]
            : throw new InvalidOperationException(Dialect.Hinted(".Via(…) says where an example came from: put it after .Example(…)"));
    }

    /// <summary>What the check runs: <paramref name="body"/> over each input the chain draws or was given.</summary>
    internal Asked Asked(Delegate check, Action<object?[]> body, (string Test, string File, int Line) at) =>
        Asked(
            Names.Of(check, [.. Draws.Select(drawing => drawing.Name)]),
            check.Method.DeclaringType?.Assembly ?? throw new ArgumentException("a check needs a method", nameof(check)),
            body,
            at);

    /// <summary>
    /// What the check runs, as another language's entry points ask it: <paramref name="names"/>,
    /// the check's parameters' names, each draw's own where null, and <paramref name="tests"/>,
    /// the test's assembly, as that language reads them from its check.
    /// </summary>
    internal Asked Asked(IReadOnlyList<string?> names, Assembly tests, Action<object?[]> body, (string Test, string File, int Line) at) =>
        new(
            at.Test,
            source => [.. Draws.Select(drawing => drawing.Draw(source))],
            body,
            [.. names.Select((name, place) => name ?? Draws[place].Name)],
            Examples,
            Seed,
            Tries,
            tests,
            Identity.Of(at.Test),
            (at.File, at.Line),
            string.Join(",", Draws.Select(drawing => drawing.Shape)),
            Id)
        { Exhaustively = Exhaustively, Allowed = Allowed };
}

/// <summary>What a property's <c>Id</c> takes.</summary>
internal static class Keys
{
    /// <summary><paramref name="name"/>, where it's letters, digits, <c>.</c>, <c>_</c> and <c>-</c>; refused where it isn't.</summary>
    internal static string Checked(string name) =>
        name is { Length: > 0 } && name.All(character => char.IsAsciiLetterOrDigit(character) || character is '.' or '_' or '-')
            ? name
            : throw new ArgumentException($"an id is letters, digits, '.', '_' and '-', as a folder's name is: {name}", nameof(name));
}
