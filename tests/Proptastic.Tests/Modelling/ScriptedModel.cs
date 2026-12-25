using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Proptastic.Modelling;

namespace Proptastic.Tests.Modelling;

/// <summary>
/// A model kept in memory, as a process's lines would reach it: it greets with its hello, then
/// answers each line it's sent as <c>answering</c> says, null being a model that stopped.
/// </summary>
internal sealed class ScriptedModel(string? hello, Func<string, string?>? answering = null) : IModelLines
{
    private readonly Queue<string> waiting = new(hello is null ? [] : [hello]);
    private readonly Lock gate = new();

    internal List<string> Sent { get; } = [];

    internal bool Closed { get; private set; }

    /// <summary>Whether sending is refused, as a pipe to a model that stopped refuses it.</summary>
    internal bool Refusing { get; init; }

    public void Send(string line)
    {
        if (Refusing)
        {
            throw new ModelFailure("Broken pipe");
        }
        lock (gate)
        {
            Sent.Add(line);
            if (answering?.Invoke(line) is { } answer)
            {
                waiting.Enqueue(answer);
            }
        }
    }

    public string? Receive()
    {
        lock (gate)
        {
            return waiting.TryDequeue(out var line) ? line : null;
        }
    }

    public string? Close()
    {
        Closed = true;
        return null;
    }

    /// <summary>A model of a year's leap: <c>leap</c> for a year divisible by 4, <c>common</c> for the rest, which answers whether it's a leap year.</summary>
    internal const string LeapHello =
        """{"model":"LeapYear","outcomes":[{"name":"leap","about":"divisible by 4"},{"name":"common","about":null}],"proved":["leap_iff"],"version":"1.2.0"}""";

    /// <summary><c>LeapYear</c>'s answer to a line holding one year.</summary>
    internal static string LeapAnswer(string line)
    {
        if (!long.TryParse(line[1..^1], out var year))
        {
            return """{"error":"not a year"}""";
        }
        var leap = year % 4 == 0;
        return $$"""{"outcome":"{{(leap ? "leap" : "common")}}","answer":{{(leap ? "true" : "false")}}}""";
    }

    /// <summary>A model of a counter that counts each increment it's sent, <c>counted</c>, which answers the count after each.</summary>
    internal const string CountHello = """{"model":"Counter","outcomes":[{"name":"counted","about":null}],"proved":[],"version":"0.1.0"}""";

    /// <summary><c>Counter</c>'s answer to a line holding one list of increments: the count after each.</summary>
    internal static string CountAnswer(string line)
    {
        var inside = line[2..^2];
        var increments = inside.Length == 0 ? 0 : inside.Split(',').Length;
        return $$"""{"outcome":"counted","answer":[{{string.Join(",", Enumerable.Range(1, increments))}}]}""";
    }

    /// <summary>The <c>LeapYear</c> model, started in memory.</summary>
    internal static ModelSession LeapYear() => new("command", new ScriptedModel(LeapHello, LeapAnswer));
}
