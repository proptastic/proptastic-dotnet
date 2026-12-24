using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;

namespace Proptastic.Running;

/// <summary>
/// What the environment says a run is: <c>PROPTASTIC_SEED</c>, <c>PROPTASTIC_TRIES</c>,
/// <c>PROPTASTIC_REDRAWS</c>, <c>PROPTASTIC_DIR</c>, <c>PROPTASTIC_REPLAY</c>,
/// <c>PROPTASTIC_CORPUS</c>, <c>PROPTASTIC_CORPUS_RECORD</c>, <c>PROPTASTIC_PROFILE</c> and
/// <c>COLUMNS</c>. A blank variable counts as not set.
/// </summary>
internal static class Settings
{
    /// <summary>The settings a scope says, over the environment's, for the code it runs; null outside one.</summary>
    private static readonly AsyncLocal<IReadOnlyDictionary<string, string>?> Scoped = new();

    /// <summary>
    /// What <paramref name="variable"/> says: the scope's value where one says it, else the
    /// environment's; null where neither does, or it's blank.
    /// </summary>
    internal static string? Said(string variable)
    {
        var said = Scoped.Value is { } scoped && scoped.TryGetValue(variable, out var value)
            ? value
            : Environment.GetEnvironmentVariable(variable);
        return string.IsNullOrWhiteSpace(said) ? null : said;
    }

    /// <summary>
    /// Runs what follows, until the scope is disposed, with <paramref name="settings"/> over the
    /// environment's, as Java's system properties win over its variables, without changing the
    /// process's environment: each async flow has its own, so tests running at once can each
    /// name their own folders.
    /// </summary>
    internal static IDisposable Within(IReadOnlyDictionary<string, string> settings)
    {
        var outer = Scoped.Value;
        Scoped.Value = settings;
        return new Restore(() => Scoped.Value = outer);
    }

    /// <summary>Whether <c>PROPTASTIC_REPLAY</c> leaves replay on: the saved counterexample tried first, and saved.</summary>
    internal static bool Replays() => !"false".Equals(Said("PROPTASTIC_REPLAY")?.Trim(), StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Whether each failing input is added to the corpus: <c>PROPTASTIC_CORPUS_RECORD</c>, else
    /// only in the <c>nightly</c> profile, <c>PROPTASTIC_PROFILE</c>.
    /// </summary>
    internal static bool Records() => Said("PROPTASTIC_CORPUS_RECORD")?.Trim().ToLowerInvariant() switch
    {
        "true" => true,
        "false" => false,
        _ => Profile() == "nightly",
    };

    /// <summary>Whether <c>PROPTASTIC_EVENTS</c> leaves events on: each property's event and its manifest line, off on a mutant's run.</summary>
    internal static bool Events() => !"false".Equals(Said("PROPTASTIC_EVENTS")?.Trim(), StringComparison.OrdinalIgnoreCase);

    /// <summary>The profile, <c>PROPTASTIC_PROFILE</c>: <c>local</c>, <c>pr</c> or <c>nightly</c>, <c>local</c> unless it says one of them.</summary>
    internal static string Profile() => Said("PROPTASTIC_PROFILE")?.Trim().ToLowerInvariant() switch
    {
        "pr" => "pr",
        "nightly" => "nightly",
        _ => "local",
    };

    /// <summary>The tries a property makes when nothing says.</summary>
    internal const int TriesByDefault = 100;

    /// <summary>The seed <c>PROPTASTIC_SEED</c> says, if it says one; refused where it says something else.</summary>
    internal static Seed? SeedSaid()
    {
        var said = Said("PROPTASTIC_SEED");
        if (said is null)
        {
            return null;
        }
        return Seed.Parse(said) ?? throw new ArgumentException(Seed.Refusal(said, "PROPTASTIC_SEED"));
    }

    /// <summary>The tries <c>PROPTASTIC_TRIES</c> says, if it says a whole number above 0.</summary>
    internal static int? TriesSaid() =>
        int.TryParse(Said("PROPTASTIC_TRIES"), NumberStyles.None, CultureInfo.InvariantCulture, out var tries)
            && tries > 0
            ? tries
            : null;

    /// <summary>How many times the explain phase draws each draw and part afresh unless said (decision 89).</summary>
    internal const int RedrawsByDefault = 20;

    /// <summary>
    /// How many times the explain phase draws each draw and part afresh: what
    /// <c>PROPTASTIC_REDRAWS</c> says, a whole number, 0 turning it off; else 20.
    /// </summary>
    internal static int Redraws() =>
        int.TryParse(Said("PROPTASTIC_REDRAWS"), NumberStyles.None, CultureInfo.InvariantCulture, out var redraws)
            ? redraws
            : RedrawsByDefault;

    /// <summary>The width a failure is printed to.</summary>
    internal static int Width() => Report.Block.LineWidth(Said("COLUMNS"));

    private sealed class Restore(Action restore) : IDisposable
    {
        public void Dispose() => restore();
    }
}
