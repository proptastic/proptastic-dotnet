using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Proptastic.Modelling;

/// <summary>The lines to and from a model: a process's input and output, or, in proptastic's own tests, a model kept in memory.</summary>
internal interface IModelLines
{
    /// <summary>Writes <paramref name="line"/> and a line break to the model; it throws a <see cref="ModelFailure"/> where it can't.</summary>
    void Send(string line);

    /// <summary>The next line the model wrote, without its line break; null when it stopped without one.</summary>
    string? Receive();

    /// <summary>Stops the model, once the property is done with it: null, or a warning when it had to be killed.</summary>
    string? Close();
}

/// <summary>
/// Something wrong with a model, as a property's failure says it: it stopped, said an error or
/// something that isn't an answer, or couldn't be started at all.
/// </summary>
internal sealed class ModelFailure(string message, UnstartedLean? unstarted = null) : Exception(message)
{
    /// <summary>The Lean model whose program couldn't start, when that's what went wrong: the property is skipped rather than failed where that's on (decision 179).</summary>
    internal UnstartedLean? Unstarted { get; } = unstarted;
}

/// <summary>A Lean model whose program couldn't start, as Lean isn't installed or <c>lake build</c> hasn't run (decision 179): its name, its program and its Lake project.</summary>
internal sealed record UnstartedLean(string Name, string Program, string Project)
{
    /// <summary>The line a skip of <paramref name="test"/> says, naming the model and how to build it.</summary>
    internal string Line(string test) =>
        $"proptastic: {test} skipped: couldn't start the Lean model {Name}, {Program}: run `lake build` in {Project}, "
        + $"or set {Running.Setting.ModelUnavailableSkip.Variable}=off to fail instead";
}

/// <summary>One of a model's outcomes, as its first line names it, and what it means, if it says.</summary>
internal sealed record ModelOutcome(string Name, string? About);

/// <summary>What a model's first line says: its name, outcomes, what it proved, and its version, if it gives one.</summary>
internal sealed record Hello(string Name, IReadOnlyList<ModelOutcome> Outcomes, IReadOnlyList<string> Proved, string? Version)
{
    /// <summary>What <paramref name="line"/> says, a model's first line; it throws a <see cref="ModelFailure"/> where it can't be read.</summary>
    internal static Hello Of(string line)
    {
        var hello = Object(line, "first line, naming the model and its outcomes,");
        return new(
            hello["model"]?.Text ?? "null",
            [.. (hello["outcomes"]?.Items ?? []).Select(outcome => new ModelOutcome(outcome["name"]?.Text ?? "", Said(outcome["about"])))],
            [.. (hello["proved"]?.Items ?? []).Select(proof => proof.Text)],
            Said(hello["version"]));
    }

    /// <summary>The text of a member that's there and isn't <c>null</c>.</summary>
    private static string? Said(ModelJson? member) => member is null || member == ModelJson.Null ? null : member.Text;

    /// <summary><paramref name="line"/> read as a JSON object, or that it isn't one, <paramref name="what"/> saying which line it was.</summary>
    internal static ModelJson Object(string line, string what)
    {
        try
        {
            if (Read.Of(line) is ModelJson.Obj read)
            {
                return read;
            }
        }
        catch (JsonException)
        {
            // said below, as any line that isn't an object is
        }
        throw new ModelFailure($"the model's {what} isn't a JSON object: {line}");
    }
}

/// <summary>A model's answer to one try: which of its outcomes it is, and what the code should answer.</summary>
internal sealed record ModelAnswer(string Outcome, ModelJson Answer);

/// <summary>A model, started: once for a property's every try. Its kind, <c>Lean</c> or <c>command</c>, its first line and version, and the lines to and from it.</summary>
internal sealed class ModelSession
{
    private readonly IModelLines lines;

    /// <summary>The model of <paramref name="kind"/> that <paramref name="lines"/> reach, its first line read; it throws a <see cref="ModelFailure"/> where it can't be.</summary>
    internal ModelSession(string kind, IModelLines lines)
    {
        Kind = kind;
        this.lines = lines;
        if (lines.Receive() is not { } first)
        {
            lines.Close();
            throw new ModelFailure("proptastic: the model stopped without a word");
        }
        try
        {
            Hello = Hello.Of(first);
        }
        catch (ModelFailure unread)
        {
            lines.Close();
            throw new ModelFailure("proptastic: " + unread.Message);
        }
        Version = Hello.Version;
    }

    internal string Kind { get; }

    internal Hello Hello { get; }

    /// <summary>Its version: the one its first line gives, else a Lean model's Lake package's; none for a command model that gives none (decision 37).</summary>
    internal string? Version { get; set; }

    /// <summary><c>model Trading.reserve 0.1.0</c>: the model, and its version when it has one (decision 37).</summary>
    internal string Named => $"model {Hello.Name}" + (Version is { } version ? " " + version : "");

    /// <summary>The model's answer for <paramref name="values"/>, a try's draws in an array; it throws a <see cref="ModelFailure"/> where the model said an error, stopped, or said something that isn't an answer.</summary>
    internal ModelAnswer Ask(ModelJson values)
    {
        try
        {
            lines.Send(values.Line);
        }
        catch (ModelFailure stopped)
        {
            throw new ModelFailure($"the model {Hello.Name} stopped ({stopped.Message})");
        }
        var line = lines.Receive() ?? throw new ModelFailure($"the model {Hello.Name} stopped without a word");
        var answer = Hello.Object(line, "an answer");
        if (answer["error"] is { } error)
        {
            throw new ModelFailure($"the model {Hello.Name} said: {error.Text}");
        }
        return new ModelAnswer(answer["outcome"]?.Text ?? "", answer["answer"] ?? ModelJson.Null);
    }

    /// <summary>Stops the model: null, or a warning when it had to be killed.</summary>
    internal string? Close() => lines.Close();
}
