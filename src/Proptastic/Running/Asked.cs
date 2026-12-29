using System;
using System.Collections.Generic;
using System.Reflection;
using Proptastic.Report;

namespace Proptastic.Running;

/// <summary>What a property's check runs: how it draws its inputs and runs its body, and what it was asked.</summary>
internal sealed record Asked(
    string Test,
    Func<Source, object?[]> Draw,
    Action<object?[]> Body,
    IReadOnlyList<string?> Names,
    IReadOnlyList<Example> Examples,
    Seed? Seed,
    int? Tries,
    Assembly Tests,
    Identity? Identity = null,
    (string Path, int Line) At = default,
    string Shape = "",
    string? Key = null)
{
    /// <summary>Whether the property runs every value its draws can take, once each, in place of random tries: <c>.Exhaustively()</c>.</summary>
    internal bool Exhaustively { get; init; }

    /// <summary>Whether a random pass over few ways hints at <c>.Exhaustively()</c>: a plain property's draws, not steps, whose property has no such word.</summary>
    internal bool HintsExhaustively { get; init; } = true;

    /// <summary>Where the runs of its steps end, where it visits every state in place of random tries: <c>.InEveryState(…)</c>.</summary>
    internal IPlaces? Places { get; init; }

    /// <summary>The health checks said to be fine for the property, each with why: <c>.Allow(…)</c>.</summary>
    internal IReadOnlyDictionary<string, string> Allowed { get; init; } = new Dictionary<string, string>();

    /// <summary>The model the property follows, <c>.Follows(…)</c>: its claim printed and its outcomes judged on a pass.</summary>
    internal IFollowed? Following { get; init; }

    /// <summary>
    /// The test's name as a failure's header shows it: with the name its framework shows it by,
    /// where the code gives one, quoted after it, <c>Keeps_size ("sorting keeps every element")</c>
    /// (decision 180).
    /// </summary>
    internal string Shown => Identity?.DisplayName is { } display ? $"{Test} ({Escaping.Quoted(display)})" : Test;

    /// <summary>The key of the property's corpus: <c>id.</c> and its <c>.Id(…)</c>, else its test's id.</summary>
    internal string? CorpusKey => Key is { } id ? "id." + id : Identity?.Id;
}
