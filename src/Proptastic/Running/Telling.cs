using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using Proptastic.Files;
using Proptastic.Json;
using Proptastic.Report;
using Proptastic.Stateful;

namespace Proptastic.Running;

/// <summary>How many tries a run made: those that passed or failed, those discarded, the corpus entries run, and the random ones that passed.</summary>
internal sealed class Count
{
    internal int Tried { get; set; }

    internal int Discarded { get; set; }

    internal int Entries { get; set; }

    /// <summary>The tries drawn at random that passed: what <c>howSure</c> is worked from.</summary>
    internal int Random { get; set; }

    /// <summary>Each <c>Target</c> label's best score, where any try scored; else null.</summary>
    internal IReadOnlyList<KeyValuePair<string, double>>? Targets { get; set; }

    /// <summary>The most tries the run makes now: those asked for, doubled while a <c>Require</c> share is unsure.</summary>
    internal int Limit { get; set; }

    /// <summary>The budget, as a run says it, where it ran out before the tries did; else null.</summary>
    internal string? Budget { get; set; }
}

/// <summary>What a failure said: its report, and the parts of it an event holds.</summary>
internal sealed record Said(string Rendered, string Counterexample, IReadOnlyList<string> FailsForAny, string? Pin, string? Rerun)
{
    /// <summary>The input's replay token (decision 226), whether its report shows it or not; null for a pinned example.</summary>
    internal Token? Token { get; init; }
}

/// <summary>
/// How a property failed though no input broke its check, so with no counterexample (decision
/// 218): why, as its event says it, the names of what it's about, and the failure's whole message.
/// </summary>
internal sealed record Ending(string Why, IReadOnlyList<string> Names, string Rendered)
{
    /// <summary>It failed a health check (decision 46).</summary>
    internal const string HealthCheck = "healthCheck";

    /// <summary>It discarded ten tries for each it was to check.</summary>
    internal const string GaveUp = "gaveUp";

    /// <summary>A label <c>Require</c> asked for was too rare, or untold with <c>PROPTASTIC_INCOMPLETE=fail</c> (decision 107).</summary>
    internal const string Coverage = "coverage";

    /// <summary>A model's outcome or a spec's action never came up, or came up though <c>.Unreachable</c> said it can't.</summary>
    internal const string Outcomes = "outcomes";

    /// <summary>A check made once the tries ran failed, and no try fails when it runs again.</summary>
    internal const string Flaky = "flaky";

    /// <summary>It couldn't visit every state, or two runs to one state went on from it differently (decision 223).</summary>
    internal const string States = "states";
}

/// <summary>A failure on an input the run found, for its event.</summary>
internal sealed record Finding(Failed Failed, string Id, Seed Seed, (int Tries, int Discarded, bool FromCorpus) Count, (bool Shrunk, int Steps, bool Flaky) Shrink, Said Said);

/// <summary>
/// What a run leaves for the CLI beside its message (decisions 29 and 61): the property's line in
/// the manifest, and its event, <c>property-passed</c>, <c>property-failed</c> or
/// <c>property-inconclusive</c>, each as its schema has it.
/// </summary>
internal sealed class Telling(Asked asked, Keeping? keeping, Classified? classified = null)
{
    /// <summary>The run's stamp: 16 hex digits drawn once in a test process, the same in every event it writes.</summary>
    private static readonly string Stamp = ((ulong)System.Random.Shared.NextInt64() ^ ((ulong)System.Random.Shared.Next() << 63)).ToString("x16", CultureInfo.InvariantCulture);

    private readonly string started = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
    private readonly Stopwatch clock = Stopwatch.StartNew();

    /// <summary>Records the property in the manifest, its fields in the contract's order, once its examples passed.</summary>
    internal void Manifest(Seed seed, string seeded, int tries, TimeSpan? budget)
    {
        if (keeping is null || asked.Identity is not { } identity)
        {
            return;
        }
        keeping.Manifest(new JsonObject
        {
            ["id"] = identity.Id,
            ["class"] = identity.ClassName,
            ["method"] = identity.Method,
            ["signature"] = identity.Method,
            ["key"] = asked.CorpusKey,
            ["domains"] = asked.Shape,
            ["seed"] = seed.ToString(),
            ["seeded"] = seeded,
            ["tries"] = tries,
            ["budget"] = budget is { } most ? Durations.Said(most) : null,
            ["profile"] = Settings.Profile(),
            ["at"] = keeping.ChainPlace(asked.At) is var (path, line) ? new JsonObject { ["path"] = path, ["line"] = line } : null,
            ["task"] = null,
            ["displayName"] = identity.DisplayName,
        });
    }

    /// <summary>The property passed: its tries, its corpus entries, and how sure the random ones make it.</summary>
    internal void Passed(Seed seed, Count count, IReadOnlyList<Unsure> incomplete)
    {
        var @event = PassedHead(seed, count);
        @event["statistics"] = Statistics();
        Sizes(@event);
        if (count.Targets is { } targets)
        {
            @event["targets"] = new JsonObject(targets.Select(target => KeyValuePair.Create(target.Key, (JsonNode?)target.Value)));
        }
        @event["durationMs"] = clock.ElapsedMilliseconds;
        if (incomplete.Count > 0)
        {
            @event["incomplete"] = Incomplete(incomplete);
        }
        asked.Following?.Said(@event);
        if (count.Random > 0)
        {
            @event["howSure"] = HowSure(count.Random);
        }
        keeping?.Event(@event);
    }

    /// <summary>The property passed on the one input <paramref name="token"/> holds, or discarded it: a pass of that try, or of none, that claims nothing.</summary>
    internal void Replayed(Seed seed, Token token, bool discarded)
    {
        var @event = PassedHead(seed, new Count { Tried = discarded ? 0 : 1, Discarded = discarded ? 1 : 0 });
        @event["statistics"] = new JsonObject();
        @event["token"] = token.ToString();
        @event["durationMs"] = clock.ElapsedMilliseconds;
        keeping?.Event(@event);
    }

    /// <summary>A pass's event as far as its budget: its tries, its seed and its corpus entries.</summary>
    private JsonObject PassedHead(Seed seed, Count count)
    {
        var @event = Head("property-passed");
        @event["tries"] = count.Tried;
        @event["discarded"] = count.Discarded;
        @event["seed"] = seed.ToString();
        @event["corpus"] = count.Entries;
        @event["profile"] = Settings.Profile();
        if (count.Budget is { } budget)
        {
            @event["budget"] = budget;
        }
        return @event;
    }

    /// <summary>Each label a pass covered too little, as an event holds it.</summary>
    private static JsonArray Incomplete(IReadOnlyList<Unsure> incomplete) =>
        new([.. incomplete.Select(label => (JsonNode?)new JsonObject
        {
            ["label"] = label.Label,
            ["held"] = label.Held,
            ["tries"] = label.Tries,
            ["needs"] = label.Asked,
            ["leans"] = label.Leans,
            ["chance"] = label.Chance,
            ["certainty"] = Settings.Certainty(),
        })]);

    /// <summary>How sure the pass is, from <paramref name="random"/> tries drawn at random: the numbers its <c>how sure:</c> line is worked from.</summary>
    private JsonObject HowSure(int random) => new()
    {
        ["passed"] = random,
        ["unit"] = asked.Following?.Unit.Json ?? Unit.Tries.Json,
        ["bound"] = 1 - Math.Pow(0.05, 1.0 / random),
    };

    /// <summary>
    /// Where the check failed, the line of the test its failure's <c>↳</c> line names, as the
    /// manifest's <c>at</c> says a place: null where the stack or the project doesn't say.
    /// </summary>
    private JsonObject? Location(Exception thrown) =>
        SourceLine.At(thrown, asked.Identity?.Type) is { } at && keeping?.Place(at) is var (path, line)
            ? new JsonObject { ["path"] = path, ["line"] = line }
            : null;

    /// <summary>The property failed on an input the run found, or on the counterexample its last run saved.</summary>
    internal void Failed(Finding found)
    {
        var @event = Head("property-failed");
        @event["id"] = found.Id;
        @event["tries"] = found.Count.Tries;
        @event["discarded"] = found.Count.Discarded;
        @event["shrinkSteps"] = found.Shrink.Steps;
        @event["fromCorpus"] = found.Count.FromCorpus;
        @event["seed"] = found.Seed.ToString();
        @event["shrunk"] = found.Shrink.Shrunk;
        @event["flaky"] = found.Shrink.Flaky;
        @event["counterexample"] = Counterexample(found.Failed.Values, found.Failed.Thrown, found.Said);
        @event["pin"] = found.Said.Pin;
        @event["failsForAny"] = new JsonArray([.. found.Said.FailsForAny.Select(name => (JsonNode?)name)]);
        Again(@event, found.Said);
        @event["assertion"] = found.Failed.Thrown.Message is { Length: > 0 } message ? message : null;
        @event["location"] = Location(found.Failed.Thrown);
        @event["statistics"] = Statistics();
        Sizes(@event);
        @event["durationMs"] = clock.ElapsedMilliseconds;
        @event["rendered"] = found.Said.Rendered;
        keeping?.Event(@event);
    }

    /// <summary>What brings a failing input back, in its <paramref name="event"/>: the rerun line, and the replay token, left out where the input has none.</summary>
    private static void Again(JsonObject @event, Said said)
    {
        @event["rerun"] = said.Rerun;
        if (said.Token is { } token)
        {
            @event["token"] = token.ToString();
        }
    }

    /// <summary>The property failed on its pinned example <paramref name="example"/>, counted from 1.</summary>
    internal void ExampleFailed(int example, (object?[] Values, Exception Thrown) failed, Said said)
    {
        var @event = Head("property-failed");
        @event["example"] = example;
        @event["shrunk"] = false;
        @event["flaky"] = false;
        @event["counterexample"] = Counterexample(failed.Values, failed.Thrown, said);
        @event["assertion"] = failed.Thrown.Message is { Length: > 0 } message ? message : null;
        @event["rendered"] = said.Rendered;
        keeping?.Event(@event);
    }

    /// <summary>
    /// The property failed though no input broke its check (decision 218): why and what about, the
    /// tries that passed and those discarded before it did, its seed and rerun line, and the
    /// message whole. It has no counterexample, so nothing is saved to replay.
    /// </summary>
    internal void Inconclusive(Ending ending, Seed seed, (int Tries, int Discarded) count, string? rerun)
    {
        var @event = Head("property-inconclusive");
        @event["why"] = ending.Why;
        @event["names"] = new JsonArray([.. ending.Names.Select(name => (JsonNode?)name)]);
        @event["tries"] = count.Tries;
        @event["discarded"] = count.Discarded;
        @event["seed"] = seed.ToString();
        @event["rerun"] = rerun;
        @event["durationMs"] = clock.ElapsedMilliseconds;
        @event["rendered"] = ending.Rendered;
        keeping?.Event(@event);
    }

    /// <summary>The counterexample as an event holds it: its text, and each value's name and text.</summary>
    private JsonObject Counterexample(object?[] values, Exception thrown, Said said) => new()
    {
        ["text"] = said.Counterexample,
        ["values"] = new JsonArray([.. values.Select((value, place) => (JsonNode?)new JsonObject
        {
            ["name"] = asked.Names[place],
            ["text"] = thrown is Traced traced ? traced.Trace.Text(raw: true) : Shown.Decimal(value),
        })]),
    };

    /// <summary>What <see cref="Properties.Classify"/> counted, each label and the tries it held on.</summary>
    private JsonObject Statistics() => new(classified?.Counts.Select(count => KeyValuePair.Create(count.Key, (JsonNode?)count.Value)) ?? []);

    /// <summary>The event's <c>sizes</c>, each row's percentiles, when any sized value was drawn (decision 100).</summary>
    private void Sizes(JsonObject @event)
    {
        if (classified is null || classified.Sizes.IsEmpty)
        {
            return;
        }
        @event["sizes"] = new JsonObject(classified.Sizes.Rows(asked.Names).Select(row => KeyValuePair.Create(
            row.Label,
            (JsonNode?)new JsonObject { ["p50"] = row.P50, ["p90"] = row.P90, ["p99"] = row.P99 })));
    }

    private JsonObject Head(string reason)
    {
        var head = new JsonObject
        {
            ["schema"] = Events.Schema,
            ["edition"] = "csharp",
            ["reason"] = reason,
            ["property"] = asked.Identity?.Named ?? asked.Test,
        };
        if (asked.Identity?.DisplayName is { } display)
        {
            head["displayName"] = display; // after property, and only where there's one (decision 180)
        }
        head["run"] = Stamp;
        head["started"] = started;
        return head;
    }
}
