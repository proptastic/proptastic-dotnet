using System;
using System.Collections.Generic;
using System.Linq;
using Proptastic.Report;

namespace Proptastic.Running;

/// <summary>The health checks a run judges its random draws by, and how it tells a run that ended with no counterexample.</summary>
internal sealed partial class Run
{
    /// <summary>How this property's choices run again, for <c>nondeterministic</c>, and what it says when they give another outcome (decision 160).</summary>
    private Again AgainFor(Seed seed) =>
        new(
            asked.Shown,
            !asked.Allowed.ContainsKey(Determinism.Check) && !ranOut,
            choices => Tried(Source.Spanned(choices))?.Thrown,
            (first, second) => Fault.Of(first, asked.Tests).Same(Fault.Of(second, asked.Tests)),
            (seed, RerunFacts(seed)));

    /// <summary>
    /// A random draw counted for the health checks, judged once their window is full, or the tries
    /// are done: the run fails on any it fails, as the same seed draws the same again, and a slow
    /// one only warns (decision 46).
    /// </summary>
    private void Healthy(Source source, Seed seed, Count count)
    {
        health.Count(source.Typed.Choices.Length, source.Rejected is not null, lastDrawing);
        if (health.Full)
        {
            Judged(seed, count);
        }
    }

    /// <summary>The health checks judged, once: a window not yet full is judged at the end of the tries, if it has 20 draws.</summary>
    private void Judged(Seed seed, Count count)
    {
        var failed = health.Judge();
        var rerun = RerunFacts(seed);
        if (health.Slowly(asked.Shown, seed, rerun) is { } slowly)
        {
            Printed.Error.WriteLine(slowly);
        }
        if (failed.Count > 0)
        {
            var message = Health.Failure($"{asked.Shown} failed a health check (seed {seed})", failed, rerun);
            Inconclusive(new Ending(Ending.HealthCheck, [.. failed.Select(check => check.Key)], message), seed, (count.Tried, count.Discarded));
            throw new InvalidOperationException(message);
        }
    }

    /// <summary>
    /// Tells the event of a run that failed though no input broke its check,
    /// <paramref name="ending"/>, after <paramref name="count"/>'s tries (decision 218): none in a
    /// search, which claims no pass.
    /// </summary>
    private void Inconclusive(Ending ending, Seed seed, (int Tries, int Discarded) count) =>
        told?.Inconclusive(ending, seed, count, RerunFacts(seed) is [{ } line] ? line.Value : null);

    /// <summary>The rerun line for <paramref name="seed"/>, as a fact, where the chain set no seed of its own.</summary>
    private List<Fact> RerunFacts(Seed seed) =>
        asked.Seed is null && Rerun.Line(asked.Identity, seed, Hosts.Of(asked.Tests)) is { } line ? [new Fact("rerun", line)] : [];
}
