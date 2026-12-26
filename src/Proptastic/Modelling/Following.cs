using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Proptastic.Json;
using Proptastic.Report;
using Proptastic.Running;

namespace Proptastic.Modelling;

/// <summary>An outcome <c>.Unreachable(…)</c> says the draws can't reach, and why.</summary>
internal sealed record Unreachable(string Outcome, string Reason);

/// <summary>
/// A try that didn't follow the model, or whose model went wrong: its message, which the try fails
/// with as a check that threw it, and what keys it in place of its message's shape: for an answer
/// the model doesn't give, the model, as every such answer fails from the same place.
/// </summary>
internal sealed class Unfollowed(string message, string? key = null) : Exception(message)
{
    internal string? Key { get; } = key;
}

/// <summary>
/// A model being followed (decisions 33, 37 and 77): the model, the outcomes <c>.Unreachable</c>
/// says the draws can't reach and why, and what the tries reached, each outcome's count and the
/// smallest input that reached it.
/// </summary>
internal sealed class Following : IFollowed
{
    private readonly Dictionary<string, int> counts = [];
    private readonly Dictionary<string, string> smallest = [];

    /// <summary>The outcome the last try reached and its input, counted once the run counts the try: a try run again, by the shrinker or a check of the run's own, isn't.</summary>
    private (string Outcome, string Input)? pending;

    /// <summary>Follows <paramref name="session"/>, with the outcomes <paramref name="unreachable"/> names left out; refused when it names an outcome the model hasn't got.</summary>
    internal Following(ModelSession session, IReadOnlyList<Unreachable> unreachable)
    {
        var named = session.Hello.Outcomes.Select(outcome => outcome.Name).ToList();
        if (unreachable.FirstOrDefault(said => !named.Contains(said.Outcome)) is { } unknown)
        {
            session.Close();
            throw new ModelFailure($"proptastic: the model {session.Hello.Name} has no outcome {Escaping.Quoted(unknown.Outcome)}: it has {string.Join(", ", named)}");
        }
        Session = session;
        Unreachable = unreachable;
    }

    internal ModelSession Session { get; }

    internal IReadOnlyList<Unreachable> Unreachable { get; }

    /// <summary>How many tries reached any outcome.</summary>
    internal int Tries => counts.Values.Sum();

    /// <summary>
    /// One try: the model's answer for <paramref name="values"/>, the try's draws, shown as
    /// <paramref name="input"/>, then the code's, <paramref name="answer"/>, which must be it.
    /// </summary>
    internal void Tried(object?[] values, string input, Func<object?> answer)
    {
        pending = null;
        var sent = Writing(() => new ModelJson.Arr([.. values.Select(Written.Of)]), "the try's values");
        ModelAnswer said;
        try
        {
            said = Session.Ask(sent);
        }
        catch (ModelFailure wrong)
        {
            throw new Unfollowed(wrong.Message);
        }
        var did = Writing(() => Written.Of(answer()), "the code's answer");
        pending = (said.Outcome, input);
        if (!did.Allows(said.Answer))
        {
            throw new Unfollowed(
                $"does not follow {Session.Named} ({Session.Kind})\nmodel {Session.Hello.Name} said {said.Answer.Shown}, code said {did.Shown} (outcome {said.Outcome})",
                "follows " + Session.Named);
        }
    }

    private static ModelJson Writing(Func<ModelJson> write, string what)
    {
        try
        {
            return write();
        }
        catch (NotWritten unwritten)
        {
            throw new Unfollowed($"{what} couldn't be written as JSON: {unwritten.Message}");
        }
    }

    /// <summary>
    /// Counts the try just run, which the run counted, toward the outcome it reached, keeping its
    /// input when it's the smallest that has: the shorter, then the first in order.
    /// </summary>
    public void Counted()
    {
        if (pending is not var (outcome, input))
        {
            return;
        }
        pending = null;
        counts[outcome] = counts.GetValueOrDefault(outcome) + 1;
        if (!smallest.TryGetValue(outcome, out var kept) || Smaller(input, kept))
        {
            smallest[outcome] = input;
        }
    }

    internal static bool Smaller(string one, string kept) =>
        one.Length < kept.Length || (one.Length == kept.Length && string.CompareOrdinal(one, kept) < 0);

    /// <summary>Why <c>.Unreachable</c> says <paramref name="outcome"/> can't come up, if it does.</summary>
    internal string? Why(string outcome) => Unreachable.FirstOrDefault(said => said.Outcome == outcome)?.Reason;

    /// <summary>
    /// <c>followed model Trading.reserve 0.1.0 on 1,000 tries (Lean; proved reserve_keeps_within) ·
    /// outcomes approved 640 · rejected 360</c>: what a pass checked, and which version of the model.
    /// </summary>
    public Unit Unit => Unit.Tries;

    public string Claim(int random) => Claim() + HowSure.Told(random, Unit);

    internal string Claim()
    {
        var hello = Session.Hello;
        var proved = hello.Proved.Count == 0 ? "" : "; proved " + string.Join(", ", hello.Proved);
        var outcomes = hello.Outcomes.Select(outcome => Why(outcome.Name) is { } why
            ? $"{outcome.Name} unreachable ({why})"
            : outcome.Name + " " + counts.GetValueOrDefault(outcome.Name).ToString("N0", CultureInfo.InvariantCulture));
        return $"followed {Session.Named} on {Run.Counted(Tries, "try", "tries")} ({Session.Kind}{proved}) · outcomes {string.Join(" · ", outcomes)}";
    }

    /// <summary>
    /// What the run fails with when an outcome the model names never came up and isn't said to be
    /// unreachable, or one said to be unreachable came up, saying how to see it again (decision 77):
    /// the seed and the rerun line. Null when neither is so.
    /// </summary>
    public Unmet? Floor(Seed seed, string? rerun)
    {
        var name = Session.Hello.Name;
        var again = rerun is null ? "" : "\n  rerun: " + rerun;
        foreach (var outcome in Session.Hello.Outcomes)
        {
            var count = counts.GetValueOrDefault(outcome.Name);
            if (Why(outcome.Name) is { } said && count > 0)
            {
                return new(outcome.Name, $"model {name}'s outcome {outcome.Name} came up {Run.Counted(count, "time", "times")} (seed {seed}), but {Dialect.Hinted(".Unreachable")} said: {said}{again}");
            }
            if (Why(outcome.Name) is null && count == 0)
            {
                var about = outcome.About is { } text ? $" ({text})" : "";
                return new(
                    outcome.Name,
                    $"model {name}'s outcome {outcome.Name}{about} never came up in {Run.Counted(Tries, "try", "tries")} (seed {seed}), "
                    + $"so following it said nothing of that case: widen the domains, or say why it can't with {Dialect.Hinted($".Unreachable({Escaping.Quoted(outcome.Name)}, \"…\")")}{again}");
            }
        }
        return null;
    }

    /// <summary>What a pass's event says of the model it followed and its outcomes, in the model's order, with what the tries reached.</summary>
    public void Said(JsonObject @event)
    {
        var hello = Session.Hello;
        @event["model"] = new JsonObject
        {
            ["name"] = hello.Name,
            ["version"] = Session.Version,
            ["kind"] = Session.Kind,
            ["proved"] = new JsonArray([.. hello.Proved.Select(proof => (JsonNode?)proof)]),
        };
        @event["outcomes"] = new JsonArray([.. hello.Outcomes.Select(Outcome)]);
    }

    private JsonNode Outcome(ModelOutcome outcome)
    {
        var said = new JsonObject { ["name"] = outcome.Name, ["about"] = outcome.About, ["count"] = counts.GetValueOrDefault(outcome.Name) };
        if (Why(outcome.Name) is { } why)
        {
            said["unreachable"] = why;
        }
        if (smallest.TryGetValue(outcome.Name, out var input))
        {
            said["smallest"] = input;
        }
        return said;
    }
}
